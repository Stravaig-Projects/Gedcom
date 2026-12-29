using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Stravaig.Gedcom.Model.Extensions
{
    public static class GedcomDatabaseExtensions
    {
        public static void PopulateFromFile(this GedcomDatabase database, string filePath)
        {
            using FileStream gedcomFileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            database.Populate(gedcomFileStream);
        }
        
        public static void Populate(this GedcomDatabase database, Stream stream)
        {
            using TextReader streamReader = new StreamReader(stream, Encoding.UTF8);
            database.Populate(streamReader);
        }

        public static void Populate(this GedcomDatabase database, TextReader textReader)
        {
            using GedcomLineReader lineReader = new GedcomLineReader(textReader);
            GedcomRecordReader recordReader = new GedcomRecordReader(lineReader);
            database.Populate(recordReader);
        }

        public static Task PopulateFromFileAsync(this GedcomDatabase database, string filePath)
        {
            return database.PopulateFromFileAsync(filePath, CancellationToken.None);
        }

        public static async Task PopulateFromFileAsync(this GedcomDatabase database, string filePath, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using FileStream gedcomFileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            await database.PopulateAsync(gedcomFileStream, cancellationToken);
        }
        
        public static Task PopulateAsync(this GedcomDatabase database, Stream stream)
        {
            return database.PopulateAsync(stream, CancellationToken.None);
        }

        public static async Task PopulateAsync(this GedcomDatabase database, Stream stream, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using TextReader streamReader = new StreamReader(stream, Encoding.UTF8);
            await database.PopulateAsync(streamReader, cancellationToken);
        }

        public static Task PopulateAsync(this GedcomDatabase database, TextReader textReader)
        {
            return database.PopulateAsync(textReader, CancellationToken.None);
        }

        public static async Task PopulateAsync(this GedcomDatabase database, TextReader textReader, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using GedcomLineReader lineReader = new GedcomLineReader(textReader);
            GedcomRecordReader recordReader = new GedcomRecordReader(lineReader);
            await database.PopulateAsync(recordReader, cancellationToken);
        }
    }
}