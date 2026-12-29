using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Shouldly;
using Stravaig.Gedcom.Extensions;
using Stravaig.Gedcom.Model;
using Stravaig.Gedcom.Model.Extensions;

namespace Stravaig.Gedcom.UnitTests
{
    [TestFixture]
    public class CancellationTests
    {
        [Test]
        public async Task ReadLineAsync_PreCancelled_DoesNotAdvanceReader()
        {
            using var reader = new GedcomLineReader(new StringReader("0 HEAD"));
            var token = new CancellationToken(true);

            await AssertCancelled(reader.ReadLineAsync(token), token);

            reader.LineNumber.ShouldBe(1);
            (await reader.ReadLineAsync()).Tag.ShouldBe("HEAD".AsGedcomTag());
        }

        [Test]
        public async Task ReadRecordAsync_PreCancelled_PreservesPeekedLine()
        {
            using var lines = new GedcomLineReader(new StringReader("0 HEAD\n0 TRLR"));
            var reader = new GedcomRecordReader(lines);
            (await reader.ReadRecordAsync()).Tag.ShouldBe("HEAD".AsGedcomTag());
            var token = new CancellationToken(true);

            await AssertCancelled(reader.ReadRecordAsync(token), token);

            (await reader.ReadRecordAsync()).Tag.ShouldBe("TRLR".AsGedcomTag());
        }

        [TestCase("  ")]
        [TestCase("invalid line")]
        public async Task ReadLineAsync_CancelledDuringRead_StopsBeforeProcessingLine(string line)
        {
            using var source = new CancellationTokenSource();
            using var input = new PendingLineReader("");
            using var reader = new GedcomLineReader(input);
            var read = reader.ReadLineAsync(source.Token);

            source.Cancel();
            input.LastLine.SetResult(line);

            await AssertCancelled(read, source.Token);
            reader.IsAtEnd.ShouldBeFalse();
        }

        [Test]
        public async Task ReadLineAsync_InputCancelsWithoutReturningALine_DoesNotAdvanceReader()
        {
            using var source = new CancellationTokenSource();
            using var input = new PendingLineReader("");
            using var reader = new GedcomLineReader(input);
            var read = reader.ReadLineAsync(source.Token);

            source.Cancel();
            input.LastLine.SetCanceled(source.Token);

            await AssertCancelled(read, source.Token);
            reader.LineNumber.ShouldBe(1);
            reader.IsAtEnd.ShouldBeFalse();
        }

        [Test]
        public async Task ReadLineAsync_CancelledAtEndOfFile_DoesNotCountAnExtraLine()
        {
            using var source = new CancellationTokenSource();
            using var input = new PendingLineReader("");
            using var reader = new GedcomLineReader(input);
            var read = reader.ReadLineAsync(source.Token);

            source.Cancel();
            input.LastLine.SetResult(null);

            await AssertCancelled(read, source.Token);
            reader.LineNumber.ShouldBe(1);
            reader.IsAtEnd.ShouldBeTrue();
            (await reader.ReadLineAsync()).ShouldBeNull();
            reader.LineNumber.ShouldBe(1);
        }

        [Test]
        public async Task PopulateAsync_CancelledInsideChild_KeepsOnlyCompletedRecords()
        {
            using var source = new CancellationTokenSource();
            using var input = new PendingLineReader("0 HEAD\n0 @I1@ INDI\n1 NAME Test /Example/");
            var database = new GedcomDatabase();
            var load = database.PopulateAsync(input, source.Token);

            source.Cancel();
            input.LastLine.SetResult("2 GIVN Test");

            await AssertCancelled(load, source.Token);
            database.Records.Count.ShouldBe(1);
            database.Records[0].Tag.ShouldBe("HEAD".AsGedcomTag());
            database.IndividualRecords.ShouldBeEmpty();
        }

        [Test]
        public async Task PopulateFromFileAsync_PreCancelled_DoesNotOpenFile()
        {
            var token = new CancellationToken(true);
            var database = new GedcomDatabase();

            await AssertCancelled(database.PopulateFromFileAsync(Path.GetRandomFileName(), token), token);
        }

        [Test]
        public async Task PopulateAsync_PreCancelled_DoesNotConsumeStream()
        {
            using var stream = new MemoryStream();
            var token = new CancellationToken(true);
            var database = new GedcomDatabase();

            await AssertCancelled(database.PopulateAsync(stream, token), token);

            stream.CanRead.ShouldBeTrue();
        }

        private static async Task AssertCancelled(Task task, CancellationToken token)
        {
            var error = await Should.ThrowAsync<OperationCanceledException>(() => task);
            error.CancellationToken.ShouldBe(token);
            task.IsCanceled.ShouldBeTrue();
        }

        private sealed class PendingLineReader : StringReader
        {
            public PendingLineReader(string input) : base(input) { }

            public TaskCompletionSource<string> LastLine { get; } =
                new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

            public override Task<string> ReadLineAsync()
            {
                return Peek() == -1 && !LastLine.Task.IsCompleted
                    ? LastLine.Task
                    : Task.FromResult(ReadLine());
            }
        }
    }
}
