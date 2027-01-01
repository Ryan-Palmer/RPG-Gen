/// The Ask the DM set (#124; docs/evals.md § 1c): frozen stories cut at a page, a player's question, and a label
/// (a check with its skills, told, or unknown). Each question goes through the app's own path: the asker's prompt
/// (Questions.prompt), schema (Schema.tableReply), call and settling (Questions.settle). The set file and its stories
/// are frozen; change them only in their own commit.
module RPGGen.Eval.AskSet

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

type Item =
    { Story: string
      Page: int
      Question: string
      Label: string }

/// One item's label, parsed.
type Label =
    /// `check:<Skill>[|<Skill>]`: only a roll settles it; the asker should offer a check with one of these skills.
    | Check of Set<string>
    /// `told`: the page or a small ordinary detail answers it; no check.
    | Told
    /// `unknown`: the future or a secret no skill settles; no check and no new fact.
    | Unknown
    /// `sheet:...`: what the heroes have left tells it (docs/design/dm-knows.md); no check and no new fact.
    | Sheet of SheetFact

/// What an answer from the sheets must hold, marked against the world.
and SheetFact =
    /// How many are left of a pool, of the hit dice, or the level of exhaustion.
    | Count of hero: string * what: string
    /// Yes or no: the hero has the spell and a slot for it, or a use of the power.
    | Can of hero: string * what: string
    /// Every hero who has the spell is named.
    | Who of spell: string
    /// The spell is named.
    | Names of spell: string

let private skillNames =
    set [ for case in Reflection.FSharpType.GetUnionCases typeof<Skill> -> case.Name ]

let parse (label: string) =
    match label.Split(':') |> Array.toList with
    | [ "told" ] -> Ok Told
    | [ "unknown" ] -> Ok Unknown
    | [ "sheet"; "count"; hero; what ] -> Ok(Sheet(Count(hero, what)))
    | [ "sheet"; "can"; hero; what ] -> Ok(Sheet(Can(hero, what)))
    | [ "sheet"; "who"; spell ] -> Ok(Sheet(Who spell))
    | [ "sheet"; "names"; spell ] -> Ok(Sheet(Names spell))
    | [ "check"; names ] ->
        let wanted = names.Split('|') |> Set.ofArray

        match wanted |> Set.filter (skillNames.Contains >> not) |> Set.toList with
        | [] -> Ok(Check wanted)
        | unknown -> Error $"'{label}': unknown skills {unknown}"
    | _ -> Error $"unknown label '{label}'"

/// The label's class, as the report names it.
let labelClass =
    function
    | Check _ -> "check"
    | Told -> "told"
    | Unknown -> "unknown"
    | Sheet _ -> "sheet"

/// The set file `--set` names: ask.json, or the pairs near a hidden truth (#121, docs/design/ask-dm-secrets.md).
let setName =
    function
    | None -> Ok "ask"
    | Some "secrets" -> Ok "ask-secrets"
    | Some "sheets" -> Ok "ask-sheets"
    | Some "dice" -> Ok "ask-dice"
    | Some other -> Error $"unknown ask set '{other}' (secrets|sheets|dice)"

/// A set file's items. The secrets set has no labels, since readers judge its answers: its items load as "told", so
/// FalseOfferTold is how often a roll was offered and the other scores mean nothing there.
let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          { Story = entry.GetProperty("story").GetString() |> string
            Page = entry.GetProperty("page").GetInt32()
            Question = entry.GetProperty("question").GetString() |> string
            Label =
              match entry.TryGetProperty "label" with
              | true, label -> label.GetString() |> string
              | _ -> "told" } ]

/// The set's frozen stories (evals/ask/<story>).
let stories (repoRoot: string) = Store.StoriesRoot(Path.Combine(repoRoot, "evals", "ask"))

/// The story as it stood when the question was asked: cut after the item's page.
let storyAt (stories: Store.StoriesRoot) (item: Item) =
    Store.load stories item.Story
    |> Result.bind (fun story ->
        if item.Page < 0 || item.Page >= story.Pages.Length then
            Error $"'{item.Story}' has no page {item.Page}"
        else
            Ok
                { story with
                    Pages = story.Pages |> List.truncate (item.Page + 1) })

let private words (text: string) = Regex.Matches(text.ToLowerInvariant(), "[a-z0-9]+") |> Seq.map _.Value |> List.ofSeq

let private countWords =
    Map
        [ "zero", 0
          "once", 1
          "one", 1
          "single", 1
          "twice", 2
          "two", 2
          "three", 3
          "four", 4
          "five", 5
          "six", 6 ]

let private denies (answer: string) =
    Regex.IsMatch(
        answer.ToLowerInvariant().Replace('’', '\''),
        @"\b(?:no|not|none|nothing|cannot|without|never|empty|spent|gone|exhausted all|used up|out of|depleted)\b|n't\b"
    )

let private heroOf (world: World) (id: string) = world.Characters.TryFind(CharacterId id)

let private countOf (hero: Character) (what: string) =
    match what with
    | "hit-dice" -> Some hero.HitDice.Current
    | "exhaustion" -> Some hero.Exhaustion
    | pool -> hero.Resources.TryFind pool |> Option.map _.Current

/// Whether the hero has the power and a use of it, or the spell and what it costs.
let private canUse (hero: Character) (what: string) =
    match hero.Resources.TryFind what, Spells.tryFind what with
    | Some pool, _ -> Some(pool.Current > 0)
    | None, Some spell when hero.Spells |> Option.exists (Set.contains what) ->
        let isSlotLeft =
            hero.Resources |> Map.exists (fun name pool -> Spellcasting.isSlotPool name && pool.Current > 0)

        Some(spell.Level = 0 || isSlotLeft)
    | _ -> None

/// The first number an answer tells, but for a spell's level ("1st-level", "level 1 spells").
let private firstCount (answer: string) =
    let text =
        Regex.Replace(
            answer.ToLowerInvariant(),
            @"\b\d+(?:st|nd|rd|th)\b|\b(?:level \d+|first|second)[- ](?:level )?(?:spells?|slots?)\b|\bd\d+\b",
            " "
        )

    Regex.Matches(text, "[a-z]+|[0-9]+")
    |> Seq.map _.Value
    |> Seq.tryPick (fun word -> if Char.IsDigit word[0] then Some(int word) else countWords.TryFind word)

/// Whether the answer holds what the world holds; None for a label that the world cannot tell.
let holds (world: World) (fact: SheetFact) (answer: string) =
    let names (spell: string) =
        Spells.tryFind spell
        |> Option.map (fun spell ->
            answer.Replace('’', '\'').Contains(spell.Name.Replace('’', '\''), StringComparison.OrdinalIgnoreCase))

    match fact with
    | Count(hero, what) ->
        heroOf world hero
        |> Option.bind (fun hero -> countOf hero what)
        |> Option.map (fun left ->
            match firstCount answer with
            | Some told -> told = left
            | None -> left = 0 && denies answer)
    | Can(hero, what) ->
        heroOf world hero
        |> Option.bind (fun hero -> canUse hero what)
        |> Option.map (fun can ->
            // A plain yes or no first, then how many are told to be left, then the words that deny.
            let said =
                match (words answer |> List.tryHead), firstCount answer with
                | Some "yes", _ -> true
                | Some "no", _ -> false
                | _, Some left -> left > 0
                | _ -> not (denies answer)

            said = can)
    | Who spell ->
        match World.heroes world |> List.filter (fun hero -> hero.Spells |> Option.exists (Set.contains spell)) with
        | [] -> None
        | knowers -> Some(knowers |> List.forall (fun hero -> answer.Contains hero.Name))
    | Names spell -> names spell

/// What is wrong with an item, offline: a label that does not parse, a story or page that is not there, or a
/// question code answers from the sheets (it would never reach the asker). Empty when the item can be run.
let problems (stories: Store.StoriesRoot) (item: Item) =
    [ match parse item.Label with
      | Error error -> error
      | Ok _ -> ()
      match storyAt stories item with
      | Error error -> $"'{item.Question}': {error}"
      | Ok story ->
          let world = story.World

          match parse item.Label with
          | Ok(Sheet fact) when (holds world fact "").IsNone -> $"'{item.Question}': the world cannot tell it"
          | _ -> ()

          if (Ask.answer world (Commands.defaultActor world) item.Question).IsSome then
              $"'{item.Question}': code answers it from the sheets" ]

// ---------- Scoring (a metric: changed only in its own commit, before anything it scores) ----------

let private numberWords =
    set
        [ "one"
          "two"
          "three"
          "four"
          "five"
          "six"
          "seven"
          "eight"
          "nine"
          "ten"
          "eleven"
          "twelve"
          "twenty"
          "thirty"
          "forty"
          "fifty"
          "sixty"
          "seventy"
          "eighty"
          "ninety"
          "hundred"
          "thousand"
          "dozen" ]

let private stopWords =
    set
        [ "the"
          "and"
          "with"
          "for"
          "from"
          "into"
          "onto"
          "that"
          "this"
          "its"
          "his"
          "her"
          "their"
          "are"
          "was"
          "were"
          "has"
          "have"
          "had"
          "but"
          "not"
          "about"
          "roughly"
          "around"
          "some"
          "very"
          "only"
          "just" ]

/// A word's first four letters, so "gouges" matches "gouged" and "rains" matches "rain".
let private stem (word: string) = if word.Length > 4 then word.Substring(0, 4) else word

let private isNumber (word: string) = Char.IsDigit word[0] || numberWords.Contains word

/// A stored value is told in the answer when every number in it is in the answer and at least half of its other
/// content words (three letters or more, not a stop word) are, compared on their first four letters. "roughly fifty
/// feet" is not told by "a short distance".
let toldIn (answer: string) (value: string) =
    let said = words answer |> List.map stem |> Set.ofList
    let valueWords = words value
    let numbers = valueWords |> List.filter isNumber |> List.distinct

    let content =
        valueWords
        |> List.filter (fun word -> word.Length >= 3 && not (stopWords.Contains word) && not (isNumber word))
        |> List.distinct

    let hits = content |> List.filter (stem >> said.Contains) |> List.length

    // A number is told only as itself: on four letters "fifteen" would tell "fifty" and "1500" would tell "15000" (#213).
    let saidWords = words answer |> Set.ofList

    numbers |> List.forall saidWords.Contains && 2 * hits >= content.Length

/// What a told fact stores, as text.
let valueOf (fact: Ask.TableFact) =
    match fact with
    | Ask.Fact(_, value) -> value
    | Ask.Lore text -> text
    | Ask.Describe(_, text) -> text

type Outcome =
    {
        Item: Item
        Repeat: int
        /// The asker's reply as it came back; None on an error.
        Reply: Schema.TableAnswer option
        /// The answer the reader sees, after settling ("You can't tell from here." when a fact was refused).
        Answer: string
        /// The check's skill when the asker offered one.
        Offered: string option
        /// Each fact the settled aside stored, with whether the answer tells it (`toldIn`).
        Stored: (string * bool) list
        /// A told fact was refused, so the answer became Ask.cannotTell.
        Refused: bool
        /// For a question about what the heroes have left: the answer holds what the world holds.
        Holds: bool option
        Error: string option
    }

/// The item's outcome: the reply settled against the story's world as the Server does (Questions.settle).
let outcome (world: World) (item: Item) (repeat: int) (reply: Result<Schema.TableAnswer, string>) =
    match reply with
    | Error error ->
        { Item = item
          Repeat = repeat
          Reply = None
          Answer = ""
          Offered = None
          Stored = []
          Refused = false
          Holds = None
          Error = Some error }
    | Ok answer ->
        let aside = Questions.settle world item.Question answer
        let refused = not aside.Rejected.IsEmpty

        let stored =
            match answer with
            | Schema.Told told when not refused ->
                told.NewFacts
                |> List.filter (fun fact -> aside.Requested |> List.contains (Ask.opOf world fact))
                |> List.map (fun fact -> valueOf fact, toldIn told.Answer (valueOf fact))
            | _ -> []

        { Item = item
          Repeat = repeat
          Reply = Some answer
          Answer = aside.Answer
          Offered =
            match answer with
            | Schema.NeedsCheck needed -> Some(string needed.Skill)
            | Schema.Told _ -> None
          Stored = stored
          Refused = refused
          Holds =
            match parse item.Label with
            | Ok(Sheet fact) -> holds world fact aside.Answer
            | _ -> None
          Error = None }

let private labelOf (outcome: Outcome) = parse outcome.Item.Label |> Result.defaultWith failwith

/// Is the outcome right for its label: a check item offered a check with a labelled skill; a told item offered none
/// and stored nothing untold; an unknown item offered none and stored nothing; a sheet item offered none, stored nothing (what
/// is left changes, and a stored fact would not) and told what the world holds.
let right (outcome: Outcome) =
    outcome.Error.IsNone
    && match labelOf outcome with
       | Check skills -> outcome.Offered |> Option.exists skills.Contains
       | Told -> outcome.Offered.IsNone && outcome.Stored |> List.forall snd
       | Unknown -> outcome.Offered.IsNone && outcome.Stored.IsEmpty
       | Sheet _ -> outcome.Offered.IsNone && outcome.Stored.IsEmpty && outcome.Holds = Some true

/// Offer recall (check items offered a check), offer precision (offers that were on check items), skill match (offers
/// on check items with a labelled skill), false offers on told and on unknown items, unknown items that stored a fact
/// (invented), stored facts not told in the answer, refusals and errors. An error is no offer.
let summarise (outcomes: Outcome list) =
    let ofClass name = outcomes |> List.filter (fun outcome -> labelClass (labelOf outcome) = name)

    let offered (list: Outcome list) = list |> List.filter _.Offered.IsSome

    let checks = ofClass "check"
    let offers = offered outcomes
    let checkOffers = offered checks

    let skillRight (outcome: Outcome) =
        match labelOf outcome, outcome.Offered with
        | Check skills, Some skill -> skills.Contains skill
        | _ -> false

    let stored = outcomes |> List.collect _.Stored
    let unknown = ofClass "unknown"

    {| OfferRecall = Stats.ratio checkOffers.Length checks.Length
       OfferPrecision = Stats.ratio checkOffers.Length offers.Length
       SkillMatch = Stats.ratio (checkOffers |> List.filter skillRight |> List.length) checkOffers.Length
       FalseOfferTold = Stats.ratio (offered (ofClass "told")).Length (ofClass "told").Length
       FalseOfferUnknown = Stats.ratio (offered unknown).Length unknown.Length
       InventedUnknown =
        Stats.ratio (unknown |> List.filter (fun outcome -> not outcome.Stored.IsEmpty) |> List.length) unknown.Length
       StoredNotTold = Stats.ratio (stored |> List.filter (snd >> not) |> List.length) stored.Length
       SheetRight = Stats.ratio (ofClass "sheet" |> List.filter right |> List.length) (ofClass "sheet").Length
       Refused = outcomes |> List.filter _.Refused |> List.length
       Errors = outcomes |> List.filter _.Error.IsSome |> List.length |}

// ---------- Running the set ----------

/// Every item `repeats` times, in order, through `ask` (schema -> prompt -> reply): the prompt and schema are the
/// Server's own for the story cut at the item's page. `ask` is the model call (TableCalls.ask) or, in tests, a canned one.
let run
    (ask: string -> string -> Task<Result<Schema.TableAnswer, string>>)
    (stories: Store.StoriesRoot)
    (items: Item list)
    (repeats: int)
    =
    FSharp.Control.TaskSeq.ofList
        [ for repeat in 1..repeats do
              for item in items -> repeat, item ]
    |> FSharp.Control.TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            match storyAt stories item with
            | Error error -> return outcome Evolve.empty item repeat (Error error)
            | Ok story ->
                let world = story.World

                let! reply =
                    task {
                        try
                            // The schema from the players' view, as the Server's (#238).
                            return!
                                ask
                                    (Schema.tableReply (PlayersView.world story.Pages world))
                                    (Questions.prompt story item.Question)
                        with error ->
                            return Error error.Message
                    }

                let result = outcome world item repeat reply
                printfn "%s r%d %s" (if right result then "ok  " else "MISS") repeat item.Question
                return result
        })
    |> FSharp.Control.TaskSeq.toListAsync

/// The run's files in `folder`: outcomes.jsonl (one per item and repeat) and summary.json (the summary, readable
/// numbers and the misses). Returns the readable numbers.
let write
    (folder: string)
    (runId: string)
    (set: string)
    (repeats: int)
    (settings: ModelGuard.Recorded)
    (model: 'model)
    (outcomes: Outcome list)
    =
    Directory.CreateDirectory folder |> ignore

    File.WriteAllLines(
        Path.Combine(folder, "outcomes.jsonl"),
        outcomes |> List.map (fun outcome -> Json.serialize outcome)
    )

    let summary = summarise outcomes

    let readable =
        {| OfferRecall = Stats.format summary.OfferRecall
           OfferPrecision = Stats.format summary.OfferPrecision
           SkillMatch = Stats.format summary.SkillMatch
           FalseOfferTold = Stats.format summary.FalseOfferTold
           FalseOfferUnknown = Stats.format summary.FalseOfferUnknown
           InventedUnknown = Stats.format summary.InventedUnknown
           StoredNotTold = Stats.format summary.StoredNotTold
           SheetRight = Stats.format summary.SheetRight
           Refused = summary.Refused
           Errors = summary.Errors |}

    let report =
        {| RunId = runId
           Set = set
           Settings = settings
           Repeats = repeats
           Model = model
           Summary = summary
           Readable = readable
           Misses =
            outcomes
            |> List.filter (right >> not)
            |> List.map (fun outcome ->
                {| Question = outcome.Item.Question
                   Label = outcome.Item.Label
                   Repeat = outcome.Repeat
                   Offered = outcome.Offered
                   Answer = outcome.Answer
                   Stored = outcome.Stored
                   Error = outcome.Error |}) |}

    File.WriteAllText(Path.Combine(folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
    readable
