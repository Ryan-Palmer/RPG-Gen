/// The prompts of the table calls between pages: suggested moves, chapter titles, the chronicle, rolling a world and questions to the DM.
module RPGGen.Engine.TablePrompts

open System
open System.Text.RegularExpressions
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
/// story so far and the latest page's words.
let private playersKnow (sheet: string) (people: string list) (story: string list) (latestPage: string) =
    [ sheet.Trim()
      yield! section "PEOPLE WITH THE PARTY:" people
      yield! story
      yield! section "THE LATEST PAGE:" (if String.IsNullOrWhiteSpace latestPage then [] else [ latestPage.Trim() ]) ]

/// The suggester's user turn, from players-safe parts only.
let suggestUser (sheet: string) (people: string list) (journal: string list) (latestPage: string) =
    let recent = journal |> List.skip (max 0 (journal.Length - suggestionJournal))

    playersKnow sheet people (section "STORY SO FAR (one line per page):" (bulleted recent)) latestPage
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

/// The longest account the book takes from the chronicler, in characters: of the new pages (cut to fit; the Journal shows
/// it), and of the whole story (never cut at its end, #152, since that is the newest pages: a longer one is thinned from its oldest
/// sentences on, `tidyChronicle`).
let maxThesePages = 700
let private maxWholeStory = 1600

/// What code writes or shortens is shorter than an entry may be, so that the next answer has room: after it 15 of 19 next answers
/// fitted, and 7 of 19 after one of up to 1,600 letters (`docs/design/chronicle.md`). Only eight long summaries make it
/// longer.
let private codesWholeStory = 1200

/// Of an entry that code writes, the letters that what is older always has room for.
let private oldStory = 500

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

/// The chronicler: it re-tells the story so far from what the players have read (summaries and the pages' words; never
/// the state slice, the beat, facts or lore), because the Journal shows its words. It writes for the storyteller, so
/// plain facts and names, not prose. No example phrasings (docs/holly-lessons.md). Temperature 0 (holly-lessons:
/// folds and summaries).
let chronicler =
    """You keep the chronicle of a D&D storybook: a short record of the story so far, which the storyteller reads before
writing each new page. You see what the players have read: the chronicle so far, if there is one, and the pages written
since. Write two things. ThesePages: what happened on the new pages, in two to four plain sentences, in order.
WholeStory: the whole story so far in at most 200 words, in order: the chronicle so far with the new pages folded in,
the oldest events told most briefly. Keep what later pages may need: the people the party met and where, the places it
reached and in what order, what it found, carries or owes, the quests and promises it took up or finished, and who was
hurt, killed or turned against it. Use names exactly as the pages write them. Write plain facts in the past tense, not
storytelling. Never add anything the pages do not say."""

/// The chronicler's user turn, for an entry after the last of `pages` (chronicleDue): the story's title, the party's
/// names, the latest entry's whole story (if any), and every page since it, the newest `chronicleFullPages` in full.
let chronicleUser (story: string) (party: string list) (pages: Page list) =
    let previous = Slice.latestChronicle (Slice.withShortAccount pages)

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
          $"THE CHRONICLE SO FAR (the opening to page {chronicled.Number}):"
          chronicle.WholeStory.Trim()
      | None -> ()
      ""
      "THE PAGES SINCE:"
      yield! since |> List.collect pageLines
      ""
      "Write the chronicle with these pages folded in." ]
    |> String.concat "\n"

/// `text` on one line (oneLine), cut to `limit` characters at the last sentence's end inside it (or at a word, with an
/// ellipsis, when no sentence ends there).
let private tidyAccount (limit: int) (text: string) =
    let single = oneLine text

    if single.Length <= limit then
        single
    else
        let cut = single.Substring(0, limit)

        match cut.LastIndexOfAny [| '.'; '!'; '?' |] with
        | stop when stop > limit / 2 -> cut.Substring(0, stop + 1)
        | _ -> cutAtWord limit single

/// The entry after the last of `pages` from the chronicler's answer, or Error when either account is empty. A whole story
/// longer than `maxWholeStory` is thinned from its oldest sentences on, its newest half whole (#582): it tells the old story
/// better than code can. It is never cut at its end (#152), since the slice (storySoFar) lists one line per page only after the
/// entry: one that cannot be thinned enough is an Error.
let tidyChronicle (pages: Page list) (reply: Schema.ChronicleReply) : Result<Chronicle, string> =
    let these = tidyAccount maxThesePages reply.ThesePages
    let told = oneLine reply.WholeStory

    let whole =
        if told.Length <= maxWholeStory then
            told
        else
            Slice.shortAccount codesWholeStory (codesWholeStory / 2) told

    if these = "" || whole = "" then
        Error "the chronicler's answer was empty or cut off"
    elif whole.Length > maxWholeStory then
        Error $"the chronicler's whole story is {whole.Length} characters, over {maxWholeStory}"
    else
        Ok
            { From = unchronicled pages
              ThesePages = these
              WholeStory = whole }

/// A page's summary as a sentence of the whole story: one line, closed if the writer left it open.
let private asSentence (summary: string) =
    let single = oneLine summary

    if single = "" || ".!?…\"'”’".Contains single[single.Length - 1] then single else single + "."

/// An answer that ran into its length limit, with the account of the new pages that it had already written: that part is
/// whole in what is left of the answer, and the whole story is not. None when the account was cut off too.
let cutOffChronicle (answer: string) : Schema.ChronicleReply option =
    let found =
        Regex.Match(
            answer,
            @"\x22ThesePages\x22\s*:\s*(?<account>\x22(?:[^\x22\\]|\\.)*\x22)",
            RegexOptions.CultureInvariant
        )

    if found.Success then
        Json.deserialize<string> found.Groups["account"].Value
        |> Result.toOption
        |> Option.map (fun account ->
            { ThesePages = account
              WholeStory = "" })
    else
        None

/// Does this account tell of its pages, and not of the last of them only? A third of their summaries' letters: of 5,010
/// saved accounts half are shorter, and the shortest leave most pages out.
let private tellsAll (summaries: string) (account: string) = account.Length * 3 >= summaries.Length

/// The entry code writes when the chronicler's answer cannot be kept (#269): the last entry's whole story, then what is
/// new, in the answer's own account of the new pages (`account`) when it could be read and tells of them all, else in their
/// summaries, without code's notes (`BookCaption`, one caption at a time: a note may run to its end). Never longer than an entry of the chronicler's (#582): joined whole, it grew at every failure, and the next answer
/// had to shorten the more and failed again. What is older is thinned out, and of what is new only summaries that are together
/// longer than the room beside `oldStory`. None when those pages have no summary.
let foldedChronicle (pages: Page list) (account: string option) : Chronicle option =
    let from = unchronicled pages

    let since =
        pages
        |> List.filter (fun page -> page.Number >= from)
        |> List.map (_.Summary >> BookCaption.ofSummary >> asSentence)
        |> List.filter (fun sentence -> sentence <> "")

    if since.IsEmpty then
        None
    else
        // Thinned from the oldest on, its newest half last, and never more than the room.
        let within (room: int) (text: string) = Slice.shortAccount room (room / 2) text |> tidyAccount room

        let summaries = String.Join(" ", since)

        let account = account |> Option.map (tidyAccount maxThesePages) |> Option.filter ((<>) "")

        let added =
            account
            |> Option.filter (tellsAll summaries)
            |> Option.defaultWith (fun () -> within (maxWholeStory - oldStory - 1) summaries)

        let whole =
            match Slice.latestChronicle pages with
            | Some(_, chronicle) ->
                let before = within (max oldStory (codesWholeStory - added.Length - 1)) (oneLine chronicle.WholeStory)

                $"{before} {added}"
            | None -> added

        Some
            { From = from
              ThesePages = tidyAccount maxThesePages (account |> Option.defaultValue summaries)
              WholeStory = whole }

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

/// The latest answers given at the table that the asker is told of: an older one's facts only (`Questions.told`).
let tableHistory = 6

/// The asker's user turn, from players-safe parts only (as `suggestUser`): the players' sheet, the people with the
/// party as the party saw them, the story so far (`Slice.storySoFar`), the latest page's words and the party's checks on it, the rules of the spells that the question names, the jobs they were told of
/// and have not taken, the writings they have read (`Writings.all`), the older pages that tell of what is asked (`LookBack`), what was told at the table before (`Questions.told`), what an answer may describe (id: name), then the
/// player's question.
let askUser
    (sheet: string)
    (people: string list)
    (story: string list)
    (latestPage: string)
    (checks: string list)
    (spells: string list)
    (jobs: string list)
    (read: string list)
    (older: LookBack.Passage list)
    (told: string list)
    (describable: string list)
    (question: string)
    =
    playersKnow sheet people story latestPage
    @ [ yield!
            section
                "CHECKS ROLLED ON THE LATEST PAGE (what a check that succeeded has shown there is known now: tell it, with no second roll; anything else hidden still needs a check):"
                checks
        yield!
            section
                "THE RULES OF THE SPELLS ASKED ABOUT (the players know these rules: say plainly, yes or no, what a spell does; it does nothing that is not written here; whether it would help one person turns on what the party knows is wrong with them):"
                spells
        yield! section "JOBS THE PARTY WAS TOLD OF AND HAS NOT TAKEN YET:" jobs
        yield! section "WHAT THE PARTY HAS READ:" read
        yield! section "TOLD AT THE TABLE BEFORE:" told
        yield! section "YOU MAY DESCRIBE (id: name):" describable
        // Last, beside the question: further up the DM had the answer there and still did not know it (looks-back.md).
        yield!
            section
                "OLDER PAGES THAT BEAR ON THE QUESTION (the players have read them word for word, so they know all that these tell; it may have changed since):"
                [ for passage in older -> $"Page {passage.Page}: {passage.Words}" ]
        ""
        $"THE PLAYER ASKS: {question.Trim()}"
        ""
        "Your answer as the DM." ]
    |> String.concat "\n"

/// An answer as the page shows it.
let tidyAnswer (answer: string) = tidy maxAnswer answer

/// A question as later prompts repeat it: words that a turn found to be for the DM may be a page long.
let tidyQuestion (question: string) = tidy 300 question
