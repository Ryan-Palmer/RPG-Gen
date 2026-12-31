/// The endurance check (docs/design/endurance.md): does a long story hold up? Code reads every page, no model, and says
/// nothing about how good the story is.
module RPGGen.Eval.Endurance

open System
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Weight =
    /// Wrong whatever the story is.
    | Broken
    /// May be right: a reader looks at the page.
    | Look

type Finding =
    { Page: int
      Weight: Weight
      Check: string
      What: string }

let private finding page weight check what =
    { Page = page
      Weight = weight
      Check = check
      What = what }

/// The world after each page.
let private worldsOf (pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.tail

/// What `found` tells on each page and did not tell on the page before: a lasting fault stands once, where it began.
let private whenNew (found: 'at -> string list) (steps: (Page * 'at) list) : (Page * string) list =
    steps
    |> List.mapFold
        (fun earlier (page, at) ->
            let now = found at

            now
            |> List.filter (fun told -> not (Set.contains told earlier))
            |> List.map (fun told -> page, told),
            Set.ofList now)
        Set.empty
    |> fst
    |> List.concat

// ---------- The page's words ----------

/// A page of fewer words than this says nothing happened.
let private fewestWords = 25

/// How a whole page ends: a stop, with a closing quote or bracket behind it.
let private wholeEnd = Regex(@"[.!?…—][""'”’\)\]\*_]*$", RegexOptions.Compiled)

/// What no reader should see: JSON, a code fence, a chat template's marks, an id with its hyphens and number.
let private machine =
    Regex(@"```|\{""|""\s*:\s*[\[\{""]|<\|?[a-z_]+\|?>|\\n|\\u[0-9a-f]{4}", RegexOptions.Compiled)

let private sentences (text: string) =
    Regex.Split(text, @"(?<=[.!?])[""”’]*\s+")
    |> Array.map _.Trim()
    |> Array.filter (fun sentence -> sentence.Length > 30)
    |> Array.toList

let private wordsOf (earlier: Page list) (page: Page) : Finding list =
    let text = page.Narration.Trim()
    let words = (Pacing.words text).Length

    [ if text = "" then
          finding page.Number Broken "empty page" "no words"
      elif words < fewestWords then
          finding page.Number Look "short page" $"{words} words"
      if text <> "" && not (wholeEnd.IsMatch text) then
          finding page.Number Broken "cut page" $"ends in \"{text.Substring(max 0 (text.Length - 30))}\""
      match machine.Match text with
      | found when found.Success -> finding page.Number Broken "machine words" found.Value
      | _ -> ()
      if page.Summary.Trim() = "" then
          finding page.Number Look "no summary" "the journal has an empty line"
      match sentences text |> List.countBy id |> List.filter (fun (_, count) -> count > 1) with
      | [] -> ()
      | twice -> finding page.Number Broken "said twice on a page" $"{twice.Length} sentences"
      let told = earlier |> List.collect (_.Narration >> sentences) |> Set.ofList

      match sentences text |> List.filter told.Contains with
      | [] -> ()
      | again -> finding page.Number Look "a sentence of an earlier page" $"{again.Length} sentences" ]

// ---------- Gold and things ----------

let private outside =
    Regex(
        @"\b(pay|paid|buy|bought|give|hand|offer|toss|coin|gold|spend|bribe|tip|purse|price|donate)",
        RegexOptions.IgnoreCase
    )

/// Gold and things that left the party with nothing that says why. Gains (of `Gains`) are the other side.
let private losses (before: World) (after: World) (page: Page) : Finding list =
    let members = before.Party |> List.filter (fun who -> List.contains who after.Party)

    let gold (world: World) = members |> List.choose world.Characters.TryFind |> List.sumBy _.Purse

    let lost = gold before - gold after
    let events = Evolve.pageEvents page

    let paid =
        events
        |> List.exists (function
            | RansomPaid _
            | PromisePaid _
            | PromiseKept _ -> true
            | _ -> false)

    let holds (world: World) (item: Item) =
        not (item.Tags.Contains "destroyed")
        && Denials.holderOf world Set.empty (Id.item item.Id)
           |> Option.exists (fun who -> List.contains who members)

    let saidIn (text: string) (item: Item) =
        item.Name.Split([| ' '; '-'; '\'' |])
        |> Array.exists (fun word -> word.Length > 3 && text.Contains(word, StringComparison.OrdinalIgnoreCase))

    let gone =
        before.Items.Values
        |> Seq.filter (fun item ->
            holds before item
            && not (after.Items.TryFind item.Id |> Option.exists (holds after))
            && not (saidIn page.Input item))
        |> List.ofSeq

    let twice =
        events
        |> List.filter (function
            | GoldChanged _
            | PromisePaid _ -> true
            | _ -> false)
        |> List.countBy id
        |> List.filter (fun (_, count) -> count > 1)

    [ if lost > 0 && not paid && not (outside.IsMatch page.Input) then
          finding page.Number Look "gold gone" $"{lost} gold, and the player's words do not speak of paying"
      for item in gone do
          finding page.Number Look "thing gone" $"{item.Name}, and the player's words do not name it"
      if not twice.IsEmpty then
          finding page.Number Look "the same gold twice" $"{twice.Length} changes made twice" ]

let private gains (pages: Page list) : Finding list =
    Gains.ofStory pages
    |> List.collect (fun (page, gains) ->
        gains
        |> List.choose (fun gain ->
            match gain.Kind, gain.Behind with
            | (Gains.Goods | Gains.Xp | Gains.HitPoints), Gains.Free why ->
                Some(finding page.Number Look $"{gain.Kind} from nothing" $"{gain.Amount}: {why}")
            | _ -> None))

// ---------- One place each, and a way on ----------

/// People alive under one name, and the party's things of one name in two hands: made twice, or in two places.
let private twins (world: World) : string list =
    let living =
        world.Characters.Values
        |> Seq.filter (fun one -> one.Life <> Dead && Names.isNamedPerson one.Name)
        |> Seq.countBy (fun one -> Names.nameKey one.Name)

    [ for name, count in living do
          if count > 1 then
              $"{count} living people are called {name}"
      for name, count in world.Locations.Values |> Seq.countBy (fun place -> Names.nameKey place.Name) do
          if count > 1 then
              $"{count} places are called {name}" ]

/// Why the party may not get on from here: a reader looks, for the fallen wake in time and a page may open a way.
let private stranded (pages: Page list) (world: World) : string list =
    let here = world.Locations.TryFind world.PartyLocation

    [ if World.allDown world && world.Combat.IsNone then
          "every living hero is down and no fight is on"
      if
          world.Combat.IsNone
          && here |> Option.exists _.Exits.IsEmpty
          && not ((Chart.ofPages pages world).Places |> List.exists (fun place -> place.MaySetOut && not place.Here))
      then
          "no way leads on from here" ]

/// What the pages of a story, the opening first, show to be wrong or worth a look, in the order of the pages.
let ofStory (pages: Page list) : Finding list =
    let worlds = worldsOf pages
    let steps = List.zip pages worlds
    let pairs = List.pairwise steps
    let broken check found = found |> List.map (fun (page: Page, what) -> finding page.Number Broken check what)
    let look check found = found |> List.map (fun (page: Page, what) -> finding page.Number Look check what)

    [ yield!
          pairs
          |> List.map (fun ((_, before), (page, after)) -> page, (before, after))
          |> whenNew (fun (before, after) -> Invariants.check before after)
          |> broken "invariant"
      yield!
          steps
          |> whenNew (fun world ->
              [ if not (world.Locations.ContainsKey world.PartyLocation) then
                    "the party is nowhere" ])
          |> broken "no place"
      for (_, before), (page, after) in pairs do
          yield! Invariants.checkPage before page |> List.map (finding page.Number Broken "invariant")
          yield! losses before after page

          yield! ProseMetrics.recreations before page |> List.map (finding page.Number Broken "somebody made again")
      yield! gains pages
      yield! steps |> whenNew twins |> look "one name, two of them"

      yield!
          steps
          |> List.map (fun (page, world) -> page, (page, world))
          |> whenNew (fun (page, world) -> stranded (List.truncate (page.Number + 1) pages) world)
          |> List.filter (fun (page, _) -> page.Number > 0) // the opening's ways are made after it
          |> look "no way on"
      for index, page in List.indexed pages do
          yield! wordsOf (List.truncate index pages) page

          if page.Number <> index then
              finding page.Number Broken "page number" $"stands at {index}"
      // The last page's notes may still be on their way.
      for page in List.truncate (pages.Length - 1) pages do
          if page.Plotted.IsNone then
              finding page.Number Look "no plot step" "the storyteller's notes after this page are missing" ]
    |> List.sortBy (fun found -> found.Page, found.Weight, found.Check)

// ---------- Time and size ----------

let private median (values: float list) =
    match List.sort values with
    | [] -> 0.0
    | sorted -> sorted[sorted.Length / 2]

/// The middle seconds of each stage over the pages of each stretch of fifteen, the slowest stages first.
let stretches (pages: Page list) : (string * float list) list =
    let turns = pages |> List.filter (fun page -> page.Number > 0) |> List.chunkBySize 15

    turns
    |> List.collect (List.collect (_.Timings >> Map.toList >> List.map fst))
    |> List.distinct
    |> List.map (fun stage -> stage, turns |> List.map (List.choose (fun page -> page.Timings.TryFind stage) >> median))
    |> List.sortByDescending (snd >> List.max)

/// The context that play loads Gemma with (scripts/dev.ps1 mode play).
let playContext = 12288

/// One request to the model as the recorder between the server and LM Studio saw it (spikes/endurance/recorder.mjs).
type Request =
    {
        Page: int
        Name: string
        Status: int
        Seconds: float
        Prompt: int option
        Reply: int option
        /// The most tokens the reply may have.
        Most: int option
        Finish: string option
        Problem: string option
    }

/// The requests that failed, were cut, or would not fit in play: LM Studio refuses or cuts one whose prompt and reply
/// are longer than its context, and an eval's context is twice play's.
let ofRequests (requests: Request list) : Finding list =
    [ for request in requests do
          // The run itself kills the server in the middle of a turn: one such page is due for each kill.
          if request.Problem = Some "the server hung up" then
              finding request.Page Look "the server hung up" request.Name
          elif request.Status <> 200 || request.Problem.IsSome then
              let why = request.Problem |> Option.defaultValue ""
              finding request.Page Broken "request failed" $"{request.Name}: {request.Status} {why}"

          // A question of one word asks for one token and is always "cut".
          if request.Finish = Some "length" && request.Most |> Option.forall (fun most -> most > 8) then
              finding request.Page Look "reply cut" $"{request.Name}: {request.Reply} tokens"

          match request.Prompt with
          | Some prompt when prompt + (request.Reply |> Option.defaultValue 0) > playContext ->
              finding request.Page Broken "too long for play" $"{request.Name}: {prompt} tokens of {playContext}"
          | Some prompt when prompt + (request.Most |> Option.defaultValue 0) > playContext ->
              finding request.Page Look "little room for the reply" $"{request.Name}: {prompt} tokens of {playContext}"
          | _ -> () ]
