/// The prompts of the table calls between pages: suggested moves, chapter titles, the chronicle, rolling a world and questions to the DM.
module RPGGen.Engine.TablePrompts

open System
open RPGGen.Core

/// `text` on one line, spaces collapsed.
let private oneLine (text: string) =
    String.Join(" ", text.Split([| ' '; '\t'; '\r'; '\n' |], StringSplitOptions.RemoveEmptyEntries))

/// The first `limit` characters, back to the last word's end, with an ellipsis.
let private cutAtWord (limit: int) (single: string) =
    let cut = single.Substring(0, limit)

    match cut.LastIndexOf ' ' with
    | space when space > 0 -> cut.Substring(0, space).TrimEnd(',', ';', ':') + "…"
    | _ -> cut + "…"

/// `text` on one line, cut at `limit` on a word.
let private tidy (limit: int) (text: string) =
    let single = oneLine text
    if single.Length <= limit then single else cutAtWord limit single

/// A titled block after a blank line, or nothing when it has no lines.
let private section (title: string) (lines: string list) = if lines.IsEmpty then [] else "" :: title :: lines

/// Page summaries as a list.
let private bulleted (lines: string list) = lines |> List.map (fun line -> $"- {line.Trim()}")

// ---------- Suggested moves (#43) ----------

/// The suggester: three moves for a reader who is unsure what to write. It sees only the players' view (never the
/// state slice above, which holds hidden exits, facts, lore and people's hit points), so a move cannot give a secret
/// away. No example moves (docs/holly-lessons.md: quoted phrasings become stock phrases).
let suggester =
    """You suggest what the party might do next in a D&D storybook game, for a reader who is unsure what to write.
You see only what the players know. Write three different moves for the party, each one short sentence of at most
twelve words, in the imperative, naming who acts when it matters:
  Bold: a daring move that takes a risk.
  Careful: a cautious move that learns more or keeps the party safe.
  Strange: an odd or surprising move that still fits this world.
Use only the people, places and things named below, and only what the party could try right now.
Never say how a move turns out."""

/// The journal lines the suggester sees: the latest few, oldest first.
let suggestionJournal = 6

/// A move as long as the chip shows it, at most.
let maxMove = 120

/// What the players know: their sheet (StoryView.playersSheet), the people with the party as the party saw them, the
/// journal's latest one-line summaries and the latest page's words.
let private playersKnow (sheet: string) (people: string list) (journal: string list) (latestPage: string) =
    let recent = journal |> List.skip (max 0 (journal.Length - suggestionJournal))

    [ sheet.Trim()
      yield! section "PEOPLE WITH THE PARTY:" people
      yield! section "STORY SO FAR (one line per page):" (bulleted recent)
      yield! section "THE LATEST PAGE:" (if String.IsNullOrWhiteSpace latestPage then [] else [ latestPage.Trim() ]) ]

/// The suggester's user turn, from players-safe parts only.
let suggestUser (sheet: string) (people: string list) (journal: string list) (latestPage: string) =
    playersKnow sheet people journal latestPage
    @ [ ""; "Three moves for the party now: one bold, one careful, one strange." ]
    |> String.concat "\n"

/// One move as the chip shows it.
let tidyMove (move: string) = tidy maxMove move

// ---------- Chapter titles (#113) ----------

/// The chapter titler: one short title for a chapter that has just begun. It sees only what the players know (the
/// players' view: journal summaries and the page's own words, never the state slice), so a title cannot give a secret
/// away. No example titles (docs/holly-lessons.md: quoted phrasings become stock phrases), and nothing in the prompt
/// is quoted, so the model has no quotation marks to copy.
let chapterTitler =
    """You title the chapters of a D&D storybook. A new chapter has just begun, and you write its title.
You see only what the players know. Write one title of two to six words, in title case, with no numbering and no final
full stop. Name what the chapter turns on: a place, a person, a thing or a danger that appears below. Use only names
that appear below. Never hint at anything the players have not seen. Do not repeat the title of an earlier chapter,
nor reuse its main word. The plain name given below says only where or why the chapter begins: you may improve on it."""

/// The chapter titler's user turn, from players-safe parts only: the story's title, the chapter's plain name (made by
/// code from places and quests the players know), the earlier chapters' lines ("Chapter II: ..."), the summaries of the
/// pages just before it, and the page that begins it (its summary and words).
let chapterTitleUser
    (story: string)
    (plainName: string)
    (earlier: string list)
    (recent: string list)
    (summary: string)
    (narration: string)
    =
    [ $"STORY: {story.Trim()}"
      $"PLAIN NAME FOR THIS CHAPTER: {plainName.Trim()}"
      yield! section "EARLIER CHAPTERS:" earlier
      yield! section "THE PAGES JUST BEFORE IT (one line per page):" (bulleted recent)
      ""
      "THE PAGE THAT BEGINS THE CHAPTER:"
      if not (String.IsNullOrWhiteSpace summary) then
          summary.Trim()
      if not (String.IsNullOrWhiteSpace narration) then
          narration.Trim()
      ""
      "The title of the chapter that begins on this page:" ]
    |> String.concat "\n"

/// The longest title the book shows, in words and in characters.
let maxTitleWords = 8
let maxTitleLength = 60

/// A title as the book shows it, or None when the model's words are not a usable title: one line, spaces collapsed,
/// surrounding quotation marks, a "Chapter II:" prefix and a final full stop removed; empty, over `maxTitleWords` words
/// or `maxTitleLength` characters is None (the chapter keeps its code-made name).
let tidyChapterTitle (title: string) : string option =
    let unprefixed =
        System.Text.RegularExpressions.Regex.Replace(
            oneLine title,
            @"^chapter\s+([0-9]+|[ivxlcdm]+|[a-z]+)\s*[:.\-–—]\s*",
            "",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
        )

    let cleaned = unprefixed.Trim().Trim('"', '\'', '“', '”', '‘', '’', '«', '»').TrimEnd('.', ' ').Trim()

    let words = cleaned.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length

    if cleaned = "" || words > maxTitleWords || cleaned.Length > maxTitleLength then
        None
    else
        Some cleaned

// ---------- The rolling chronicle (#29) ----------

/// How often the chronicler writes: once this many pages have been written since its last entry.
let chronicleEvery = 8

/// The newest pages the chronicler reads in full (summary and words); older pages since its last entry, as after a
/// failed entry or in a story begun before the chronicle, are read as their one-line summaries only, so an old story
/// of N pages costs about N summary lines (as its slice did before the chronicle), not N pages of words.
let private chronicleFullPages = 8

/// How many of the newest accounts the whole story tells in full; the older ones as their one sentence.
let private fullAccounts = 2

/// The first page the latest entry does not tell of (0 before any entry).
let private unchronicled (pages: Page list) =
    Slice.latestChronicle pages
    |> Option.map (fun (page, _) -> page.Number + 1)
    |> Option.defaultValue 0

/// Whether an entry is due after the last of `pages`: at least `chronicleEvery` pages that no entry tells of. A call that
/// failed outright (no answer at all) is due again after the next page.
let chronicleDue (pages: Page list) =
    List.tryLast pages
    |> Option.exists (fun last -> last.Number + 1 - unchronicled pages >= chronicleEvery)

/// The chronicler: it tells the pages since its last entry from what the players have read (summaries and the pages' words;
/// never the state slice, the beat, facts or lore), because the Journal shows its words. It never writes an old part again
/// (#395): what it re-told, it changed. It writes for the storyteller, so plain facts and names, not prose. No example
/// phrasings (docs/holly-lessons.md). Temperature 0 (holly-lessons: folds and summaries).
let chronicler =
    """You keep the chronicle of a D&D storybook: a short record of the story so far, which the storyteller reads before
writing each new page. You see the new pages as the players have read them, and the last account you wrote, so that you
know who is who. Write only about the new pages. Write two things. ThesePages: what happened on the new pages, in two to
four plain sentences, in order. InShort: the same pages in one plain sentence of at most 30 words, naming the places
reached and the people met, which will stand for them when they are old. Keep what later pages may need: the people the party met and where, the places it reached, what it
found, carries or owes, the quests and promises it took up or finished, and who was hurt, killed or turned against it. Use
names exactly as the pages write them. Where a page and its first line differ, the page is right. Write plain facts in the
past tense, not storytelling. Never add anything the pages do not say."""

/// The chronicler's user turn, for an entry after the last of `pages` (chronicleDue): the story's title, the party's
/// names, the latest entry's account (if any), and every page since it, the newest `chronicleFullPages` in full.
let chronicleUser (story: string) (party: string list) (pages: Page list) =
    let previous = Slice.latestChronicle pages

    let from = unchronicled pages
    let since = pages |> List.filter (fun page -> page.Number >= from)

    let full = since |> List.skip (max 0 (since.Length - chronicleFullPages))
    let fullFrom = full |> List.tryHead |> Option.map _.Number |> Option.defaultValue Int32.MaxValue

    let pageLines (page: Page) =
        let name = if page.Number = 0 then "The opening" else $"Page {page.Number}"
        let summary = page.Summary.Trim()

        [ if page.Number >= fullFrom then
              ""
              $"{name}: {summary}"

              if not (String.IsNullOrWhiteSpace page.Narration) then
                  page.Narration.Trim()
          else
              $"{name}: {summary}" ]

    [ $"STORY: {story.Trim()}"
      $"""THE PARTY: {String.Join(", ", party)}"""
      match previous with
      | Some(chronicled, chronicle) ->
          ""
          $"YOUR LAST ACCOUNT (up to page {chronicled.Number}; do not tell it again):"
          chronicle.ThesePages.Trim()
      | None -> ()
      ""
      "THE NEW PAGES:"
      yield! since |> List.collect pageLines
      ""
      "Write the chronicle of the new pages." ]
    |> String.concat "\n"

/// What code adds to an entry's text (#395): the places the party reached and the people it met on pages `from` to
/// `upTo` that `told` does not name, in order. A person counts only once a page has given the name to the reader.
let private leftOut (pages: Page list) (from: int) (upTo: int) (told: string) =
    let world = Evolve.ofPages pages

    let events =
        pages
        |> List.filter (fun page -> page.Number >= from && page.Number <= upTo)
        |> List.collect Evolve.pageEvents

    let names (name: string) (text: string) =
        let bare =
            if name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) then name.Substring 4 else name

        Cues.hasWord (bare.ToLowerInvariant()) (text.ToLowerInvariant())

    let missing (all: string list) = all |> List.distinct |> List.filter (fun name -> not (names name told))

    let places =
        events
        |> List.choose (function
            | StoryBegan(_, start) -> Some start
            | PartyMoved(toward, _) -> Some toward
            | _ -> None)
        |> List.choose (fun id -> world.Locations.TryFind id |> Option.map _.Name)
        |> missing

    let people =
        events
        |> List.choose (function
            | CharacterCreated character when character.Kind = NonPlayer -> World.tryCharacter character.Id world
            | _ -> None)
        |> List.map _.Name
        |> List.filter (fun name -> pages |> List.exists (fun page -> names name page.Narration))
        |> missing

    let sentence (heading: string) (missed: string list) =
        if missed.IsEmpty then [] else [ $"""{heading}: {String.Join(", ", missed)}.""" ]

    sentence "Places reached" places @ sentence "People met" people

/// The whole story up to a new entry that tells its pages in `these` (#395): the entries on `pages` in order, the newest
/// `fullAccounts` in full (the new one counted) and each older one as its one sentence. The last entry from before #395,
/// if there is one, stands for everything up to it with the whole story the model wrote then.
/// Code adds the names an entry leaves out (`leftOut`): the one-sentence forms lost them (24 Dec, quiz).
let private wholeStory (pages: Page list) (these: string) =
    let entries =
        pages |> List.choose (fun page -> page.Chronicle |> Option.map (fun entry -> page.Number, entry))

    let added = entries |> List.rev |> List.takeWhile (fun (_, entry) -> entry.Short.IsSome) |> List.rev

    let before =
        entries
        |> List.tryItem (entries.Length - added.Length - 1)
        |> Option.map (fun (_, entry) -> oneLine entry.WholeStory)
        |> Option.toList

    let old, recent = added |> List.splitAt (max 0 (added.Length - (fullAccounts - 1)))

    let withNames from upTo told = told :: leftOut pages from upTo told

    let last = pages |> List.tryLast |> Option.map _.Number |> Option.defaultValue 0

    String.Join(
        " ",
        before
        @ (old
           |> List.collect (fun (upTo, entry) ->
               withNames entry.From upTo (entry.Short |> Option.defaultValue entry.ThesePages)))
        @ (recent |> List.collect (fun (upTo, entry) -> withNames entry.From upTo entry.ThesePages))
        @ withNames (unchronicled pages) last these
    )

/// The entry after the last of `pages` from the chronicler's answer, or Error when either account is empty (code writes
/// the entry instead, `foldedChronicle`, #269). Nothing is cut: the newest pages come last (#152).
let tidyChronicle (pages: Page list) (reply: Schema.ChronicleReply) : Result<Chronicle, string> =
    let these = oneLine reply.ThesePages
    let short = oneLine reply.InShort

    if these = "" || short = "" then
        Error "the chronicler wrote an empty account"
    else
        Ok
            { From = unchronicled pages
              ThesePages = these
              Short = Some short
              WholeStory = wholeStory pages these }

/// A page's summary as a sentence of the whole story: one line, closed if the writer left it open.
let private asSentence (summary: string) =
    let single = oneLine summary

    if single = "" || ".!?…\"'”’".Contains single[single.Length - 1] then single else single + "."

/// The entry code writes when the chronicler's answer cannot be kept (#269): `account`, the answer's own account of the new
/// pages when it could be read, or else every new page's summary, nothing cut in the whole story. It has no better short
/// form, so it stays as it is when it is old. None when those pages have no summary.
let foldedChronicle (pages: Page list) (account: string option) : Chronicle option =
    let from = unchronicled pages

    let since =
        pages
        |> List.filter (fun page -> page.Number >= from)
        |> List.map (fun page -> asSentence page.Summary)
        |> List.filter (fun sentence -> sentence <> "")

    if since.IsEmpty then
        None
    else
        let told =
            account
            |> Option.map oneLine
            |> Option.filter (fun text -> text <> "")
            |> Option.defaultValue (String.Join(" ", since))

        Some
            { From = from
              ThesePages = told
              Short = Some told
              WholeStory = wholeStory pages told }

// ---------- Roll a world (#42) ----------

/// One class as the world roller sees it, from Core: its key, how many skills it chooses and from which (the
/// schema's names), its Expertise at level 1, and the SRD's suggested placement of the Standard Array.
let private worldClassLine (key: string) =
    match Srd.tryClass key, Creation.suggested key with
    | Some data, Some suggested ->
        let skills = data.SkillChoices |> List.map string |> String.concat ", "
        let expertise = Creation.expertiseCount key

        let expertiseText =
            if expertise = 0 then "Expertise: none" else $"Expertise: exactly {expertise} of its chosen skills"

        Some
            $"- {key}: {data.SkillCount} skills from {skills}. {expertiseText}. Suggested array: Str {suggested.Str}, Dex {suggested.Dex}, Con {suggested.Con}, Int {suggested.Int}, Wis {suggested.Wis}, Cha {suggested.Cha}."
    | _ -> None

/// The world roller: a whole new world and party from one line the reader wrote ("Surprise me" in the wizard). The
/// rules come from Core (Creation, Srd), so they cannot drift from what Core checks. No example world or character
/// (docs/holly-lessons.md: quoted examples become stock answers).
let worldRoller =
    let array = Creation.standardArray |> List.map string |> String.concat ", "

    [ "You create the start of a new D&D storybook: a world, the place where the story begins, and a party of"
      "level-1 characters, all from one line the reader wrote. Build on the line: its place, mood and kind of tale."
      "Every free-text field is plain prose, never a list. Keep within these lengths:"
      $"  Title: at most {Creation.maxTitle} characters. Character names and Place: at most {Creation.maxName} characters,"
      "  using plain letters. Every other text: one or two sentences."
      "  Genre: the kind of tale and its setting. Tone: how it should feel."
      "  Magic: how magic works here and what it costs. Limits: what never happens in this world."
      "  Place: the name of where the story begins. PlaceDescription: what the party finds there."
      "  PlaceLooks: only what a painter needs to draw the place. Weather: the weather as the story begins."
      "  StartHour: the hour of day, 0 to 23."
      $"Party: 1 to {Creation.maxParty} characters (3 unless the line says otherwise), each with a different name"
      "  and a different class unless the line asks for more of one kind. For each character:"
      "  Pronouns: She, He, They or It. Concept: who they are, in one line. Looks: only what a painter needs, the same every time they are drawn:"
      "  age, build, face and hair, clothes, one thing they carry or a mark that sets them apart."
      $"  Array: the Standard Array ({array}) placed on the six abilities, each number used exactly once."
      "  Start from the class's suggested array below; you may swap two numbers to fit the concept."
      "  Plus2 and Plus1: two different abilities, usually the two the class relies on most."
      "  Skills: exactly the class's number of skills, all from its list, none twice."
      "  Expertise: only for a class that has it, chosen from the character's own skills; otherwise an empty list."
      "The classes:"
      yield! Schema.worldClasses |> List.choose worldClassLine ]
    |> String.concat "\n"

/// The world roller's user turn: the reader's line, or a free choice when the line is empty.
let rollWorldUser (line: string) =
    match line.Trim() with
    | "" -> "The reader left the line empty: choose any world and party you like.\n\nThe new world and party."
    | words -> $"THE READER'S LINE: {words}\n\nThe new world and party for this line."

// ---------- Questions to the DM (#120) ----------

/// The asker: the DM answering a player's question at the table, between pages. It sees only the players' view (never
/// the state slice, the DM's notebook, hidden places or the dice seed), so an answer cannot give a secret away, plus
/// what was told at the table before. The roll decision comes first (#124: with "say the party does not know yet"
/// before it, Gemma answered every hidden thing with "you see nothing" and never offered a check). An answer that sets
/// something new says so in NewFacts; code checks each against the world (Ask.settle) and stores it, so later pages
/// keep to it. No example answers (docs/holly-lessons.md); the skill list classifies.
let asker =
    """You are the Dungeon Master of a D&D storybook game, answering a player's question at the table between turns.
No time passes and nothing happens in the story while you answer.
You see only what the players know: the party's sheet, the people with them, the story so far, the latest page, and
what you have told them at the table before.
First decide whether a roll is needed. Choose NeedsCheck when the answer is hidden or uncertain and a character could
find it out by trying: someone or something that may be hidden, out of sight or out of earshot; whether someone is
lying or what they mean to do; whether something is trapped; what a strange creature, mark or thing is; whether a
climb or another feat is safe. Give the one skill that would settle it (Perception to spot or hear, Investigation to
search, Insight to read a person, Arcana, History, Nature or Religion to recall lore, Survival for tracks and the
wild, Athletics to climb, jump or swim) and say in one sentence that the party would have to try; never give the
result. Never answer such a question by saying the party notices nothing or cannot tell: that gives the result.
No roll tells the future: a question about what will happen is never NeedsCheck. Choose Told, say the party cannot
know yet, and add no new facts.
Otherwise choose Told. Answer from what is written below first. If it is there, use it and add no new facts.
If it is not, you may decide a small, ordinary detail the party could plainly see or already know (how far a place is,
what the weather is like on the road, what a common thing looks like), and write each new detail in NewFacts: a Fact
(a short key and its value), a Lore line, or a Describe for someone or something listed below, then say each one in
your answer in the same words, numbers included: the players must hear every detail you set. NewFacts are only for
details nothing below already gives; never copy the page or the sheet into them. Never decide secrets, hidden things
or how anything will turn out: for the future, or what someone has not said and no roll could find out, say the party
does not know yet, and add no new facts.
Speak as the DM to the players: warm, plain and short, at most three sentences, in the second person ("you")."""

/// A table answer as the page shows it, at most.
let maxAnswer = 400

/// The latest answers given at the table that the asker sees.
let tableHistory = 6

/// The asker's user turn, from players-safe parts only (as `suggestUser`): the players' sheet, the people with the
/// party as the party saw them, the journal's summaries, the latest page's words, what was told at the table before
/// (earlier questions and answers, and the facts and lore they set), what an answer may describe (id: name), then the
/// player's question.
let askUser
    (sheet: string)
    (people: string list)
    (journal: string list)
    (latestPage: string)
    (told: string list)
    (describable: string list)
    (question: string)
    =
    playersKnow sheet people journal latestPage
    @ [ yield! section "TOLD AT THE TABLE BEFORE:" told
        yield! section "YOU MAY DESCRIBE (id: name):" describable
        ""
        $"THE PLAYER ASKS: {question.Trim()}"
        ""
        "Your answer as the DM." ]
    |> String.concat "\n"

/// An answer as the page shows it.
let tidyAnswer (answer: string) = tidy maxAnswer answer
