# `search-index.json`: format specification

This document describes the JSON file written by
`Stravaig.FamilyTreeGenerator/Requests/Handlers/RenderPersonIndexAsJsonHandler.cs`.
The file is meant to drive a search engine in a separate project. It is written for an
AI coding assistant (or a developer) building that search feature, so it states every rule
precisely, including the edge cases and quirks in the current output.

---

## 1. Location and encoding

| Item | Value |
|---|---|
| File name | `search-index.json` |
| Location | Root of the generator's `--destination-folder` (next to `people/`, `sources/`, `media/`, `data/`) |
| Encoding | UTF-8, no BOM, indented (pretty-printed) |
| Top-level value | A JSON **array** of person objects |
| Order | Sorted by the GEDCOM cross-reference id (e.g. `@I123@`) |

The writer is .NET's `Utf8JsonWriter` with the default encoder. This means **non-ASCII
characters are escaped** (`ü` becomes `ü`), as are some HTML-sensitive characters
(`'`, `+`, `<`, `>`, `&`, `` ` ``). Any standard JSON parser decodes these; do not search the
raw file text.

### Who is included

Only individuals the generator believes to be **dead** (`IsDead()`) are included. Living
people, and people whose status is unclear, are left out for privacy. Consequences:

- A `spouse` id in a `marriages` entry may refer to a person who is **not** in the file. The
  search UI must handle a missing referenced person (for example, show nothing or "private").
- The file is not a complete tree, so do not use it to infer relationships.

---

## 2. Schema overview

```jsonc
[
  {
    "id": "i123",                       // always present
    "nameParts": ["jane", "smith"],      // always present (may be empty)
    "wholeNames": ["Jane Smith"],        // always present (may be empty)
    "birth":  { /* EventDetail */ },     // optional
    "death":  { /* EventDetail */ },     // optional
    "marriages":  [ /* Marriage */ ],    // optional; omitted, not [], when none
    "residences": [ /* Residence */ ]    // optional; omitted, not [], when none
  }
]
```

Properties are always written in the order above. **Optional properties are left out
entirely when there is no data; they are never `null`.** Treat a missing property as
"unknown", not as "did not happen".

TypeScript definitions:

```ts
type SearchIndex = Person[];

interface Person {
  id: string;
  nameParts: string[];
  wholeNames: string[];
  birth?: EventDetail;
  death?: EventDetail;
  marriages?: Marriage[];
  residences?: Residence[];
}

interface EventDetail {
  date?: SearchDate;
  place?: Place;
}

interface Marriage {
  spouse?: string;      // id of the other spouse
  date?: SearchDate;
  place?: Place;
}

interface Residence {
  place: Place;         // always present
  dates: SearchDate[];  // may be empty
}

interface SearchDate {
  prose: string;        // human-readable, e.g. "between 1850 and 1855"
  type: DateType;
  calendar: Calendar;
  start?: DateBound;    // earliest possible; omitted when open-ended
  end?: DateBound;      // latest possible; omitted when open-ended
}

type DateType =
  | "date" | "interpreted"                     // a single, plain date
  | "about" | "calculated" | "estimated"       // a single, approximate date
  | "before" | "after" | "between"             // the event happened once, somewhere in a range
  | "from" | "to" | "fromTo"                   // a state that lasted over a period
  | "unknown";

interface Place {
  fullPlace: string;    // as recorded, for display: "St. Mary's, Paisley, Scotland"
  placeParts: string[]; // normalised for search: ["st marys", "paisley", "scotland"]
}

type Calendar = "gregorian" | "julian" | "hebrew" | "french" | "roman" | "unknown";

interface DateBound {
  year?: number;
  month?: number;       // 1–12
  day?: number;         // 1–31
}
```

> **Ignore the nested classes `Person`, `BdmEvent` and `Residence` inside
> `RenderPersonIndexAsJsonHandler`.** They are not used for serialisation and do not
> match the output (for example, they mention `professions`, `fromYear` and `toYear`,
> none of which are written).

---

## 3. Field reference

### 3.1 `id` (string, always present)

Built as `"i"` + the GEDCOM cross-reference id, with the surrounding `@` and any leading
or trailing `i`/`I` characters removed. The result always has exactly one lower-case `i`
prefix, whether or not the GEDCOM id had one.

| GEDCOM xref | `id` |
|---|---|
| `@I123@` | `i123` |
| `@i123@` | `i123` |
| `@123@` | `i123` |
| `@I93585620@` | `i93585620` |

Notes:
- The id is unique within the file and is the key for `marriages[].spouse`.
- The id is the person's page reference: it matches the identifier used in the URL of the
  person's page on the generated site. Build links to a person's page from this id.
- The rest of the id keeps its original letter case. This makes no difference for the usual
  numeric ids (`@I123@`).

### 3.2 `wholeNames` (string[], always present)

Every distinct name recorded for the person (GEDCOM `NAME` records: birth name, married
names, aliases and so on).

- Taken from GEDCOM `NAME` values with the `/` surname delimiters replaced by spaces, double
  spaces collapsed and the result trimmed. `Jane /Smith/` becomes `Jane Smith`.
- Letter case is **kept** as recorded.
- Duplicates are removed and the list is sorted alphabetically.
- Given names and surnames are not separated, and the name type (married, alias) is not
  recorded.
- Any punctuation in the GEDCOM is kept, such as quotes around nicknames
  (`John "Jack" Smith`), suffixes or titles if they were typed into the name.
- The array can be empty if the person has no `NAME` record.

Use for: displaying results and matching whole phrases.

### 3.3 `nameParts` (string[], always present)

The words of all `wholeNames`, prepared for token search.

- Every whole name is lower-cased (invariant culture) and split on spaces.
- Duplicates are removed and the list is sorted alphabetically.
- **Punctuation and diacritics are not removed.** `"jack"` (with its quotes), `o'brien`
  and `müller` appear as written. To match `mueller`/`muller` or `obrien`, the search
  engine must fold accents and strip punctuation itself, on both index and query.
- Hyphenated names stay as one token (`smith-jones`).

Use for: the main name-token index (prefix, exact and fuzzy matching).

### 3.4 `birth` and `death` (EventDetail, optional)

Present when the person has a GEDCOM `BIRT` (birth) or `DEAT` (death) event. Only the first
event of each kind is used. Burial, baptism and christening are **not** included.

- The object can be **empty (`{}`)** if the event exists but has neither a usable date nor
  a place. This means "the event is recorded but no details are known".
- `date`: a date object (section 4). `place`: a place object (section 5).

### 3.5 `marriages` (Marriage[], optional)

One entry for every GEDCOM `MARR` event in every family where this person is a spouse.

- `spouse`: the `id` of the other spouse in that family. It is left out if the family has no
  other spouse recorded. **The id may refer to a living person who is not in the index.**
- `date`: a date object (section 4). `place`: a place object (section 5).
- An entry can contain only `spouse`, or can even be `{}`.
- A family with no `MARR` event (a couple who never married, or with no record of it)
  produces no entry, so `marriages` does not list every partnership.
- A family with several `MARR` events produces several entries.
- Order: by family, then by event order in the GEDCOM. This is not sorted by date.
- Each marriage appears in **both** spouses' records, if both are in the index.

### 3.6 `residences` (Residence[], optional)

Built from GEDCOM `RESI` (residence) attributes.

- Only residence records with **both a date and a place** are used. Residences missing
  either one are dropped.
- Records are **grouped by place**: one entry per distinct place. Grouping uses the
  original place string, so it is case-sensitive and spacing-sensitive. Two spellings of the
  same place therefore make two entries.
- `place`: a place object (section 5).
- `dates`: one date object (section 4) for each residence record at that place, in
  ascending date order.
  - Residences are often periods (`FROM 1881 TO 1891`), or a census observation that is a
    single `date`. Use `type`, `start` and `end` to tell them apart.
  - May contain the same date twice (for example, two records for the same census).
  - May be **empty `[]`**: phrase and unparseable dates are left out of the list, but the
    place entry is still kept.
- Entries are ordered by the earliest residence date at each place.

---

## 4. The date object

Every date in the file (`birth.date`, `death.date`, `marriages[].date` and
`residences[].dates[]`) uses the same object:

```jsonc
{
  "prose": "between 1850 and 1855",  // always present
  "type": "between",                 // always present
  "calendar": "gregorian",           // always present
  "start": { "year": 1850 },         // earliest possible; omitted if open-ended
  "end":   { "year": 1855 }          // latest possible; omitted if open-ended
}
```

A date object is written only when the GEDCOM date parses into a structured date.
**Free-text "phrase" dates (`(sometime in spring)`) and unparseable dates produce no date
object at all.** For `birth`, `death` and `marriages`, the `date` property is left out; for
residences, the entry is left out of `dates`.

### 4.1 `prose` (string)

A human-readable English phrase for display. **Do not parse it.** Use `type`, `start` and
`end`. If a time is recorded, ` at HH:MM` is added to the end.

### 4.2 `type`, `start` and `end`

**The rule:** `start` is the earliest the date can be and `end` is the latest. A bound that
is not known (open-ended) is left out. A single date has both, with the same value.

| GEDCOM | `type` | `prose` | `start` | `end` |
|---|---|---|---|---|
| `3 MAR 1850` | `date` | on 3rd of March 1850 | `{1850, 3, 3}` | `{1850, 3, 3}` |
| `MAR 1850` | `date` | in March 1850 | `{1850, 3}` | `{1850, 3}` |
| `1850` | `date` | in 1850 | `{1850}` | `{1850}` |
| `INT 1850 (…)` | `interpreted` | in 1850 | `{1850}` | `{1850}` |
| `ABT 1850` | `about` | about 1850 | `{1850}` | `{1850}` |
| `CAL 1850` | `calculated` | calculated to 1850 | `{1850}` | `{1850}` |
| `EST 1850` | `estimated` | estimated as 1850 | `{1850}` | `{1850}` |
| `BEF 1855` | `before` | before 1855 | – | `{1855}` |
| `AFT 1850` | `after` | after 1850 | `{1850}` | – |
| `BET 1850 AND 1855` | `between` | between 1850 and 1855 | `{1850}` | `{1855}` |
| `FROM 1850 TO 1860` | `fromTo` | from 1850 to 1860 | `{1850}` | `{1860}` |
| `FROM 1850` | `from` | from 1850 | `{1850}` | – |
| `TO 1860` | `to` | to 1860 | – | `{1860}` |

(`{1850, 3, 3}` is short for `{"year": 1850, "month": 3, "day": 3}`.)

What the types mean (as in GEDCOM 5.5.1):

- `date`, `interpreted`: a plain date. `interpreted` means the researcher converted it from
  a free-text original, which is still shown in the GEDCOM.
- `about`, `calculated`, `estimated`: approximate. `calculated` is worked out from other
  facts (for example, age at death), `estimated` is a guess, and `about` is in between. The
  bounds hold the stated value without any leeway; the search engine adds the leeway.
- `before`, `after`, `between`: the event happened **once**, at some unknown point in the
  range.
- `from`, `to`, `fromTo`: a state that lasted **over the whole** period. This is common for
  residences.
- `unknown`: should not normally appear. It is a fallback for a date the parser accepted
  but could not classify.

### 4.3 `DateBound` (`start`/`end`)

- `year`, `month` and `day` are each written only if known. A bound with only `year` covers
  the whole year: as a `start`, `{1850}` means 1 January 1850; as an `end`, it means
  31 December 1850. The same applies to a bound with a year and month but no day.
- A bound may (rarely) be an empty object `{}` if the GEDCOM date had a qualifier but no
  usable parts.

### 4.4 `calendar`

The calendar the date was written in: `gregorian` (the default), `julian`, `hebrew`,
`french` (French Republican), `roman` or `unknown`. It comes from GEDCOM calendar escapes
such as `@#DJULIAN@`. **The numbers are not converted.** A Julian `{1750, 2, 1}` is 1 Feb
1750 in the Julian calendar, which is 12 Feb 1750 in the Gregorian calendar. At the moment,
almost every date is Gregorian. For year-level search the difference rarely matters, but
a day-level ("on this day") feature should either convert non-Gregorian dates or leave
them out. When the two halves of a range use different calendars, which is very unusual,
`calendar` is the calendar of the first half.

### 4.5 Searching on dates

- **Overlap test.** To find dates that could fall within a query range `[qFrom, qTo]`, take
  the date's range as `[start ?? -∞, end ?? +∞]` (filling in a missing month or day as
  described in 4.3) and check whether it overlaps the query range. This works for every
  `type` without special cases.
- **Leeway for approximate dates.** Widen both bounds by a tolerance that depends on
  `type`. Suggested defaults: `about` ±2 years, `calculated` ±1, `estimated` ±5;
  `date`/`interpreted` none. These are search-side settings, not facts in the file.
- **Ranking.** Rank exact (`date`) matches above approximate ones, and those above wide or
  open-ended ranges.
- **Sorting.** Sort by `start` (or `end` when `start` is missing).

## 5. The place object

Every place in the file (`birth.place`, `death.place`, `marriages[].place` and
`residences[].place`) uses the same object:

```json
"place": {
  "fullPlace": "St. Mary's, Paisley, Renfrewshire, Scotland",
  "placeParts": ["st marys", "paisley", "renfrewshire", "scotland"]
}
```

It is written whenever the GEDCOM event has a place. Both properties are always present,
but if the GEDCOM place is blank they can be `""` and `[]`.

### 5.1 `fullPlace` (string), for display

The place as recorded in the GEDCOM, with **case, accents and punctuation kept**. The only
tidying is that the place is split on commas, each part is trimmed, empty parts are
dropped, and the parts are joined again with `", "`. So
`"Paisley,, Renfrewshire , Scotland"` becomes `"Paisley, Renfrewshire, Scotland"`.

Use it for display. Don't use it for matching.

### 5.2 `placeParts` (string[]), for search

The same comma-separated parts, normalised for matching:

1. Lower-cased (invariant culture).
2. **Accents removed**: `málaga` → `malaga`, `zürich` → `zurich`. Letters that are not a
   base letter plus an accent are spelled out: `ø` → `o`, `æ` → `ae`, `œ` → `oe`,
   `ß` → `ss`, `þ` → `th`, `ð`/`đ` → `d`, `ł` → `l`.
3. **Punctuation removed.** Hyphens, dashes and `/` become spaces, so
   `Stow-on-the-Wold` → `stow on the wold`. Any other punctuation or symbol is deleted, so
   `St. Mary's` → `st marys` and `(old parish)` → `old parish`.
4. Runs of spaces are collapsed and the part is trimmed. A part that ends up empty (for
   example `?`) is dropped, so `placeParts` can have fewer elements than `fullPlace` has
   comma-separated parts.

Other rules:

- Order follows GEDCOM convention: **most specific first, country last**.
- The number of levels is **not fixed**. Index 0 may be a street, a farm, a parish or a
  town. The last element is usually, but not always, a country. Do not assume a position
  means a particular level (for example, that `[1]` is a town).
- Abbreviations and spelling variants are **not** standardised. `st marys` and
  `saint marys` are still different, so the search engine may want a small synonym list
  (`st` ↔ `saint`, `co` ↔ `county`, …).
- **Normalise search queries the same way** (lower-case, remove accents, remove
  punctuation) before comparing them with `placeParts`.
- Matching should usually check **any element**, so "born in Renfrewshire" matches any
  `placeParts` that contains `renfrewshire`. Optionally, also match a sequence of elements
  or a single word within an element (`marys` within `st marys`).

---

## 6. Example

GEDCOM (abridged):

```
0 @I123@ INDI
1 NAME Jane /Smith/
1 NAME Jane /Brown/
2 TYPE married
1 BIRT
2 DATE ABT 1850
2 PLAC Paisley, Renfrewshire, Scotland
1 DEAT
2 DATE 14 FEB 1910
2 PLAC Glasgow, Lanarkshire, Scotland
1 RESI
2 DATE FROM 1881 TO 1891
2 PLAC Paisley, Renfrewshire, Scotland
1 RESI
2 DATE 1901
2 PLAC Glasgow, Lanarkshire, Scotland
1 FAMS @F7@
0 @F7@ FAM
1 HUSB @I124@
1 WIFE @I123@
1 MARR
2 DATE 3 JUN 1872
2 PLAC Paisley, Renfrewshire, Scotland
```

Output entry:

```json
{
  "id": "i123",
  "nameParts": ["brown", "jane", "smith"],
  "wholeNames": ["Jane Brown", "Jane Smith"],
  "birth": {
    "date": {
      "prose": "about 1850",
      "type": "about",
      "calendar": "gregorian",
      "start": { "year": 1850 },
      "end": { "year": 1850 }
    },
    "place": { "fullPlace": "Paisley, Renfrewshire, Scotland", "placeParts": ["paisley", "renfrewshire", "scotland"] }
  },
  "death": {
    "date": {
      "prose": "on 14th of February 1910",
      "type": "date",
      "calendar": "gregorian",
      "start": { "year": 1910, "month": 2, "day": 14 },
      "end": { "year": 1910, "month": 2, "day": 14 }
    },
    "place": { "fullPlace": "Glasgow, Lanarkshire, Scotland", "placeParts": ["glasgow", "lanarkshire", "scotland"] }
  },
  "marriages": [
    {
      "spouse": "i124",
      "date": {
        "prose": "on 3rd of June 1872",
        "type": "date",
        "calendar": "gregorian",
        "start": { "year": 1872, "month": 6, "day": 3 },
        "end": { "year": 1872, "month": 6, "day": 3 }
      },
      "place": { "fullPlace": "Paisley, Renfrewshire, Scotland", "placeParts": ["paisley", "renfrewshire", "scotland"] }
    }
  ],
  "residences": [
    {
      "place": { "fullPlace": "Paisley, Renfrewshire, Scotland", "placeParts": ["paisley", "renfrewshire", "scotland"] },
      "dates": [
        { "prose": "from 1881 to 1891", "type": "fromTo", "calendar": "gregorian",
          "start": { "year": 1881 }, "end": { "year": 1891 } }
      ]
    },
    {
      "place": { "fullPlace": "Glasgow, Lanarkshire, Scotland", "placeParts": ["glasgow", "lanarkshire", "scotland"] },
      "dates": [
        { "prose": "in 1901", "type": "date", "calendar": "gregorian",
          "start": { "year": 1901 }, "end": { "year": 1901 } }
      ]
    }
  ]
}
```

A minimal entry, for a person with nothing known except a name:

```json
{ "id": "i500", "nameParts": ["john"], "wholeNames": ["John"] }
```

---

## 7. Guidance for building the search engine

1. **Name search.** Index `nameParts` as tokens. Normalise index and query the same way:
   lower-case, fold accents (NFD and strip combining marks), and strip punctuation.
   Support prefix matching for type-ahead and a fuzzy tolerance (edit distance 1–2), because
   historical spellings vary (`MacKay`, `McKay`, `Mackie`). A query with several terms should
   usually require every term to match some name part. The terms may come from different
   `wholeNames`; that is acceptable and helps with maiden/married name searches. Use
   `wholeNames` for display, and to rank whole-phrase matches higher.
2. **Date search.** Filter on `birth.date`, `death.date`, `marriages[].date` and
   `residences[].dates[]` using the overlap test and type-based leeway in section 4.5.
   Expect the `date` object to be missing even when an event exists.
3. **Place search.** Normalise the query as in section 5.2, then match it against any
   element of `place.placeParts`. Consider separate filters ("born in", "died in", "married in", "lived in") as
   well as a combined "any place" filter.
4. **Linking people.** Use `id` to build the link to the person's page, and to look up a
   spouse inside the index. Handle spouse ids that are not present (living people): don't
   link to them, as they have no page.
5. **Showing results.** A useful one-line summary is
   `wholeNames[0]` + birth year/place + death year/place, built from `date.prose` (or just the `start` year)
   and `place.fullPlace` (or its first one or two parts). Remember that any part may be missing.
6. **Size.** The file holds every deceased person in the tree, which can be thousands of
   entries. It is small enough to load whole in a browser and index on the client (for
   example with MiniSearch, Lunr or FlexSearch).
7. **Missing data.** No occupations, sources, parents/children, sex, burial, baptism or
   census details are in this file. Page links are not stored either: build them from `id`.
   Anything the search needs beyond the fields above has to be added to `RenderPersonIndexAsJsonHandler` first.
