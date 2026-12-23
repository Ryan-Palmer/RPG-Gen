/// Prose marks over narration (docs/evals.md "Repetition", "Re-creations", "Hostile NPCs created on calm pages"): echo, repeated and reused phrases, unknown names, re-creations of people.
module RPGGen.Eval.ProseMetrics

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

/// A 4-word phrase and the number of scored pages it appears on.
type PhraseCount = { Phrase: string; PagesUsed: int }

/// Repetition over a story's narration (#33; docs/evals.md "Repetition"). Counts, so stories pool by summing.
type Repetition =
    {
        PhrasesAcross: int // distinct 4-word phrases per scored page, summed
        RepeatedAcross: int // of them, phrases already used on any earlier page
        PhrasesWithin: int // 4-word phrase occurrences per scored page, summed
        RepeatedWithin: int // of them, occurrences beyond the first on the same page
        Top: PhraseCount list // phrases on two or more scored pages, most pages first
        /// Every phrase and the number of scored pages it is on, for pooling `RepetitionTop` over stories (#215): a
        /// story's `Top` is cut to 10 and to two or more pages, so pooling it drops a habit used once in each story.
        /// Not written to the scorecard (it holds every phrase).
        [<System.Text.Json.Serialization.JsonIgnore>]
        PagesByPhrase: Map<string, int>
    }

/// Far reuse (#31; docs/evals.md "Repetition"): old prose coming back. Counts, so stories pool by summing.
type FarReuse =
    { Phrases: int // distinct 4-word phrases per scored page, summed
      Reused: int } // of them, phrases found in the beat or narration of a page more than `farGap` pages earlier

let gameWords =
    Regex(
        @"\bDC\s*\d|\bHP\b|\bhit points?\b|\bsaving throw|\bd20\b|\b\d+\s+(points? of\s+)?damage\b|\barmou?r class\b|\blevel\s+\d|\bnatural (1|20|one|twenty)\b",
        RegexOptions.IgnoreCase
    )

let private fourGrams (text: string) =
    Pacing.words text
    |> Array.windowed 4
    |> Array.filter (Array.exists (Pacing.stopWords.Contains >> not))
    |> Array.map (String.concat " ")
    |> Set.ofArray

/// Share of this page's 4-word phrases already used in the previous `window` pages.
let echoRate (previous: string list) (text: string) =
    let mine = fourGrams text

    if mine.IsEmpty then
        0.0
    else
        let seen = previous |> List.map fourGrams |> Set.unionMany
        float (Set.intersect mine seen).Count / float mine.Count

let private fourGramOccurrences (text: string) = Pacing.phrases text

/// Repetition over `narrations` (the opening first). Only pages where `scored index` holds are measured; every
/// earlier page, scored or not, counts as already read. Phrases are the 4-word windows of `echoRate` (not made of
/// stop words alone), lower-cased.
let repetition (narrations: string list) (scored: int -> bool) =
    let occurrences = narrations |> List.map fourGramOccurrences

    // seenBefore[index]: the phrases on pages before `index`.
    let seenBefore =
        occurrences |> List.scan (fun seen grams -> Set.union seen (Set.ofArray grams)) Set.empty

    let rows =
        occurrences
        |> List.indexed
        |> List.filter (fst >> scored)
        |> List.map (fun (index, grams) ->
            let distinct = Set.ofArray grams
            distinct, (Set.intersect distinct seenBefore[index]).Count, grams.Length)

    let pagesByPhrase =
        rows |> List.collect (fun (distinct, _, _) -> Set.toList distinct) |> List.countBy id

    { PhrasesAcross = rows |> List.sumBy (fun (distinct, _, _) -> distinct.Count)
      RepeatedAcross = rows |> List.sumBy (fun (_, repeated, _) -> repeated)
      PhrasesWithin = rows |> List.sumBy (fun (_, _, total) -> total)
      RepeatedWithin = rows |> List.sumBy (fun (distinct, _, total) -> total - distinct.Count)
      Top =
        pagesByPhrase
        |> List.filter (fun (_, pages) -> pages >= 2)
        |> List.sortBy (fun (phrase, pages) -> -pages, phrase)
        |> List.truncate 10
        |> List.map (fun (phrase, pages) -> { Phrase = phrase; PagesUsed = pages })
      PagesByPhrase = Map.ofList pagesByPhrase }

/// Pages nearer than this are not "far": the slice still shows their lines, so echoing them is ordinary continuity.
let farGap = 3

/// Far reuse over `pages` (the opening first): for each page where `scored index` holds and that has a page more than
/// `farGap` pages earlier, its narration's distinct phrases (`repetition`'s) and how many of them appear in the beat
/// or narration of any such page.
let farReuse (pages: Page list) (scored: int -> bool) : FarReuse =
    let phrasesOf (text: string) = Set.ofArray (fourGramOccurrences text)

    // readBefore[index]: the phrases in the beats and narrations of the pages before `index`.
    let readBefore =
        pages
        |> List.scan (fun seen page -> Set.unionMany [ seen; phrasesOf page.Beat; phrasesOf page.Narration ]) Set.empty
        |> List.toArray

    let rows =
        pages
        |> List.indexed
        |> List.filter (fun (index, _) -> index > farGap && scored index)
        |> List.map (fun (index, page) ->
            let mine = phrasesOf page.Narration
            mine.Count, (Set.intersect mine readBefore[index - farGap]).Count)

    { Phrases = rows |> List.sumBy fst
      Reused = rows |> List.sumBy snd }

let private allow =
    set
        [ "I"
          "Monday"
          "Tuesday"
          "Wednesday"
          "Thursday"
          "Friday"
          "Saturday"
          "Sunday"
          "God"
          "Gods"
          "Lord"
          "Lady"
          "Sir"
          "Mister" ]

/// Capitalised words not at a sentence start and not a word of the state slice: invented names. Whole words (#237):
/// "Ash" is not known from "splash". The slice's words are its runs of letters, so "Bram's" holds "Bram". A simple
/// plural or singular of a slice word is known ("Kobold" from "Kobolds", "Wolves" is not: only -s and -es).
let unknownNames (sliceText: string) (text: string) =
    let known = Regex.Matches(sliceText.ToLowerInvariant(), @"\p{L}+") |> Seq.map _.Value |> Set.ofSeq

    let forms (word: string) =
        [ word
          word + "s"
          word + "es"
          if word.EndsWith "s" then
              word[.. word.Length - 2]
          if word.EndsWith "es" then
              word[.. word.Length - 3] ]

    // Not after a sentence end, an opening quote or a line break: those capitals are ordinary.
    Regex.Matches(text, @"(?<![.!?]\s)(?<![.!?][""”’]\s)(?<![""“‘'\n—-])(?<![""“‘']\s)(?<!^)\b[A-Z][a-z]{2,}\b")
    |> Seq.map _.Value
    |> Seq.filter (fun word ->
        not (allow.Contains word) && not (forms (word.ToLowerInvariant()) |> List.exists known.Contains))
    |> Seq.distinct
    |> Seq.toList

/// The named non-player characters this page creates under the name of someone who, in the state before the page
/// (what the Resolver saw), is not dead (Down counts) and is at the party's location or where the new one is made.
/// Someone created earlier on the same page is not in that state, so a crowd ("Thug", "Thug" on one page) is fine.
let recreations (before: World) (page: Page) =
    if page.Number = 0 then
        []
    else
        page.Events
        |> List.choose (function
            | CharacterCreated created when created.Kind = NonPlayer && Names.isNamedPerson created.Name -> Some created
            | _ -> None)
        |> List.filter (fun created ->
            let key = Names.nameKey created.Name

            before.Characters
            |> Map.exists (fun _ earlier ->
                Names.nameKey earlier.Name = key
                && earlier.Life <> Dead
                && (earlier.Location = before.PartyLocation || earlier.Location = created.Location)))
        |> List.map _.Name

let private socialSkills = set [ Persuasion; Deception; Insight; Intimidation; Performance ]

/// Talk or a trivial act: no roll, or a check of a social skill.
let private calmAction (action: PlannedAction) =
    match action.Kind with
    | NoRoll _
    | Ready _ -> true
    | AbilityOrSkillCheck(_, SkillCheck skill, _) -> socialSkills.Contains skill
    | _ -> false

/// A page after the opening with at least one action, every one of them calm (no fight, no risky act).
let calmPage (page: Page) = page.Number > 0 && not page.Actions.IsEmpty && page.Actions |> List.forall calmAction

/// The Hostile non-player characters this page creates, if it is calm: a fight the party did not start.
let calmHostiles (page: Page) =
    if calmPage page then
        page.Events
        |> List.choose (function
            | CharacterCreated created when created.Kind = NonPlayer && created.Attitude = Hostile -> Some created
            | _ -> None)
    else
        []

/// Creature words, as whole words with a plural s/es ("goblins", not "rat" in "pirate" or "bear" in "bearded").
let private monsterWords =
    [ "goblin"
      "wolf"
      "skeleton"
      "zombie"
      "rat"
      "spider"
      "bandit"
      "thug"
      "cultist"
      "ghoul"
      "beast"
      "bear"
      "boar"
      "orc"
      "kobold"
      "bat"
      "crab"
      "snake"
      "scout" ]
    |> List.map (fun word -> word + "(?:e?s)?")
    |> fun words -> "wolves" :: words // the one irregular plural
    |> Cues.wholeWords

/// A person, not a creature: no monster word in the concept or the name.
let isPerson (character: Character) = not (monsterWords.IsMatch(character.Concept + " " + character.Name))
