// #327, the roll with places (docs/design/world-first.md section 14). Three arms on the same worlds:
//   H: today's spine request.  P: a roll of 7 places and 5 people who live at them, one call that names them for the world and
//   picks one of three troubles, then the spine over them.  N: today's request with names and their pronouns on offer, no more.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/world-first-327/run2.fsx <check | dry | smoke | gate <part 1 to 4>>
//   check: no model; builds every request of both runs and lists what is missing.
//   dry: no model. smoke: P and N once on each of run 1's six worlds (seen). gate: H, P and N 8 times on each of the six of
//   worlds2.json (never run before), and P on the typed briefs. Writes evals/runs/<stamp>-327-places-<mode><part>/drafts.jsonl;
//   the four parts are put into one folder for marks2.fsx.
#load "../refs.fsx"
#load "places.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json.Nodes
open System.Threading
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine
open RPGGen.Eval

let mode = fsi.CommandLineArgs[1]
let text (name: string) (node: JsonNode) = (nonNull node[name]).ToString()
let samples = [ "compass", Samples.compass; "bell", Samples.drownedBell; "greyhollow", Samples.greyhollow ]
let heroes = samples |> List.collect (snd >> _.Party)

let worldsOf (file: string) =
    [ for node in (nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, file))))).AsArray() |> Seq.choose Option.ofObj do
          text "Id" node,
          { Samples.compass with
              Bible =
                  { Title = text "Title" node; Genre = text "Genre" node; Tone = text "Tone" node; Magic = text "Magic" node
                    Limits = text "Limits" node; ArtStyle = text "ArtStyle" node }
              StartName = text "StartName" node
              StartDescription = text "StartDescription" node
              StartVisual = text "StartVisual" node
              Weather = text "Weather" node
              Party =
                  [ for hero in (nonNull node["Party"]).AsArray() |> Seq.choose Option.ofObj do
                        let like = heroes |> List.find (fun known -> known.Class = text "Class" hero)
                        { like with
                            Name = text "Name" hero; Concept = text "Concept" hero
                            Visual = text "Visual" hero; Description = text "Description" hero } ] } ]

let seen, unseen = samples @ worldsOf "worlds.json", worldsOf "worlds2.json"

let worldOf (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok setup -> Evolve.fold Evolve.empty setup
    | Error problems -> failwith $"%A{problems}"

/// The typed briefs: the id, the world it opens in, the setup with the brief.
let briefs =
    [ for item in (nonNull (JsonNode.Parse(File.ReadAllText "evals/briefs/typed.json"))).AsArray() |> Seq.choose Option.ofObj do
          let brief = Json.deserialize<QuestBrief> ((nonNull item["Brief"]).ToJsonString()) |> Result.defaultWith failwith
          let opening = text "Opening" item
          text "Id" item, opening, { (samples |> List.find (fst >> (=) opening) |> snd) with Brief = Some brief } ]

// ---------- The call that puts the roll into words ----------

/// Which of the three troubles suits the world best.
type Trouble =
    | First
    | Second
    | Third

/// `Name`: the place's own name. `Line`: two sentences, as a player would hear of it. `Trade`: of whoever lives there, in this
/// world's words; "" where nobody does.
type PlaceWords =
    { Name: string
      Line: string
      Trade: string }

type Words =
    { Trouble: Trouble
      /// The region's own name, for the map's scroll (#365). The plan does not read it.
      Region: string
      Places: PlaceWords list }

let wordsSchema count = Schema.forType<Words> Schema.Ids.Empty |> Schema.exactTopList "Places" count

let subject = Pronouns.subject

let wordsRequest (world: World) (rolled: PlacesRoll.Roll) =
    let bible = world.Bible
    let start = world.Locations[world.PartyLocation]

    let place index (row: Rows.Place) =
        let who =
            match List.tryItem index rolled.People with
            | Some person -> $" Lives or works there: a {person.Trade}."
            | None -> ""

        $"{index + 1}. {row.Name}: {row.See} {row.Ask}{who}"

    [ yield "THE WORLD:"
      yield $"{bible.Title}: {bible.Genre}. Tone: {bible.Tone}. Magic: {bible.Magic}. Never: {bible.Limits}."
      yield $"The story starts at {start.Name}: {start.Description}"
      match world.Brief with
      | Some brief when not brief.Places.IsEmpty ->
          let known = brief.Places |> List.map _.Name |> String.concat ", "
          yield $"Places it has already: {known}."
      | _ -> ()
      yield ""
      yield "PLACES NEAR THE START, as bare ideas:"
      yield! rolled.Places |> List.mapi place
      yield ""
      yield "TROUBLES:"
      yield! List.zip [ "First"; "Second"; "Third" ] rolled.Troubles |> List.map (fun (key, row) -> $"- {key}: {row.What}")
      yield ""
      yield "WRITE NOW: make these places belong to this world."
      yield "- Trouble: the one that suits this world best."
      yield "- Region: what people call the country that these places lie in, two or three words, such as The High Moors."
      yield $"- Places: all {rolled.Places.Length}, in the same order. Keep what is odd about each and change only what cannot be in this world. Name: its own name, as people there say it, two or three words, no word of the start's name. Line: two short sentences, what one sees there and what people say about it; name nobody. Trade: the trade of whoever lives or works there, a few words that suit this world; empty where nobody is listed." ]
    |> String.concat "\n"

// ---------- The spine's request ----------

let fill (rolled: PlacesRoll.Roll) (words: Words) (index: int) (want: string) =
    let count = rolled.People.Length
    want
        .Replace("{other}", rolled.People[(index + 1) % count].Name)
        .Replace("{thing}", rolled.Things[index].Nature)
        .Replace("{place}", words.Places[(index + 2) % words.Places.Length].Name)

let settled (world: World) (rolled: PlacesRoll.Roll) (words: Words) =
    let trouble = rolled.Troubles[match words.Trouble with First -> 0 | Second -> 1 | Third -> 2]
    let hasBrief = world.Brief.IsSome

    let place index (row: Rows.Place, named: PlaceWords) =
        let who =
            match List.tryItem index rolled.People with
            | Some person ->
                let want =
                    if index = 0 && not hasBrief then "is behind the trouble"
                    else "wants " + fill rolled words index person.Want
                $" There: {person.Name} ({subject person.Pronouns}), {named.Trade}; {want}."
            | None -> ""

        let safe = if row.Safe then "safe" else "dangerous"
        $"  - {named.Name} ({safe}): {named.Line}{who}"

    [ yield "ALREADY SETTLED FOR THIS STORY (build it on these; the world's own rules come first):"
      if not hasBrief then
          yield $"- The trouble: {trouble.What} {rolled.People.Head.Name} is behind it, {trouble.Driver}. Where a party member already has a quest, this trouble is what stands in its way."
      yield "- The places near the start, and who is there. The story happens at these: each act's turning point is at one of them, a different one each time, and is in its Needs."
      yield! List.zip rolled.Places words.Places |> List.mapi place
      let others = if hasBrief then "Beside those the player asked for, name" else "Name"
      yield $"- Put the places and people that the story needs in the Cast, by these exact names and with these pronouns; leave out the rest. {others} no other person or place; a nameless crowd or a creature may be added." ]
    |> String.concat "\n"

let offered (rolled: PlacesRoll.Roll) =
    let names = rolled.People |> List.map (fun person -> $"{person.Name} ({subject person.Pronouns})") |> String.concat ", "
    $"NAMES FOR NEW PEOPLE: {names}. A person whom you add to the Cast takes the next name of this list, with its pronouns, in place of a name of your own. Add only the people that the story needs; the other names stay unused. Creatures, bands and places you name yourself."

let request (world: World) (added: string option) =
    let head = ArcPrompts.spineUser None world [] world.Locations[world.PartyLocation]
    match added with
    | None -> head
    | Some added ->
        let at = head.IndexOf "WRITE NOW:"
        head.Substring(0, at) + added + "\n\n" + head.Substring at

/// id, the world it is in, repeat, arm, setup.
let jobs =
    match mode with
    | "gate" ->
        // Four jobs of two plans a world and arm, so that others get a turn on the GPU; the briefs go with the last.
        let part = int fsi.CommandLineArgs[2]
        [ for repeat in part * 2 - 1 .. part * 2 do
              for id, spec in unseen do
                  for arm in [ "H"; "P"; "N" ] -> id, id, repeat, arm, spec
          if part = 4 then
              for id, opening, spec in briefs -> id, opening, 1, "P", spec ]
    | _ ->
        [ for id, spec in seen do
              for arm in [ "P"; "N" ] -> id, id, 1, arm, spec ]

let rollFor (opening: string) (repeat: int) (spec: Setup.OpeningSpec) =
    PlacesRoll.roll opening repeat (spec.Brief |> Option.map (fun brief -> brief.Places.Length) |> Option.defaultValue 0)

if mode = "check" then
    // Every request the runs can send, with each of the three troubles: a missing row or an unfilled slot shows here.
    let all = [ for id, spec in seen @ unseen do for repeat in 1..8 -> id, id, repeat, spec
                for id, opening, spec in briefs -> id, opening, 1, spec ]
    let problems =
        [ for id, opening, repeat, spec in all do
              let world = worldOf spec
              let rolled = rollFor opening repeat spec
              for trouble in [ First; Second; Third ] do
                  try
                      let words =
                          { Trouble = trouble
                            Region = "REGION"
                            Places = rolled.Places |> List.mapi (fun index row -> { Name = $"PLACE {index + 1}"; Line = row.See; Trade = "trade" }) }
                      let text = wordsRequest world rolled + request world (Some(settled world rolled words)) + request world (Some(offered rolled))
                      if text.Contains '{' || text.Contains '}' then $"{id} {repeat} {trouble}: an unfilled slot"
                      if rolled.Troubles.Length <> 3 || rolled.People.Length <> PlacesRoll.peopleCount || rolled.Things.Length <> PlacesRoll.peopleCount then
                          $"{id} {repeat}: {rolled.Troubles.Length} troubles, {rolled.People.Length} people, {rolled.Things.Length} things"
                      if (rolled.People |> List.distinctBy _.Trade).Length < rolled.People.Length then $"{id} {repeat}: a trade twice"
                  with error -> $"{id} {repeat} {trouble}: {error.Message}" ]
    printfn $"{all.Length} rolls, {problems.Length} problems"
    problems |> List.distinct |> List.iter (printfn "%s")
elif mode = "dry" then
    for id, spec in seen @ unseen do
        for repeat in 1..8 do
            let rolled = rollFor id repeat spec
            let people = rolled.People |> List.map (fun who -> $"{who.Name} ({subject who.Pronouns}) {who.Trade}") |> String.concat "; "
            let places = rolled.Places |> List.map _.Name |> String.concat ", "
            printfn $"{id} {repeat}: {people} | {places}"
    let show (id: string) (opening: string) spec =
        let world = worldOf spec
        let rolled = rollFor opening 1 spec
        let words =
            { Trouble = Second
              Region = "REGION"
              Places = rolled.Places |> List.mapi (fun index row -> { Name = $"PLACE {index + 1}"; Line = row.See; Trade = (rolled.People |> List.tryItem index |> Option.map _.Trade |> Option.defaultValue "") }) }
        printfn $"\n######## {id}\n{wordsRequest world rolled}\n\n{settled world rolled words}\n\n{offered rolled}"
    let id, spec = seen.Head
    show id id spec
    let id, opening, spec = briefs.Head
    show id opening spec
    printfn "\n%s" (wordsSchema 7)
else
    let live = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder root, RunsRoot.runId $"""327-places-{String.concat "" fsi.CommandLineArgs[1..]}""")
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded live))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let engine = Shared.create http Llm.defaults
    let writer = ArcStep.writer engine
    let ct = CancellationToken.None

    /// The seven names must differ from each other and be there; one retry, as the app's other drafts have.
    let checkedWords count (words: Words) =
        let names = words.Places |> List.map (fun place -> place.Name.Trim())
        if words.Region.Trim() = "" then Error [ "the region needs a name" ]
        elif names |> List.exists ((=) "") || words.Places |> List.exists (fun place -> place.Line.Trim() = "") then Error [ "every place needs a Name and a Line" ]
        elif (names |> List.distinct).Length < count then Error [ "two places have the same name" ]
        else Ok words

    for id, opening, repeat, arm, spec in jobs do
        (ModelGuard.ensure (ModelGuard.live live) $"before {id} {repeat}").GetAwaiter().GetResult()
        let world = worldOf spec
        let rolled = rollFor opening repeat spec
        let clock = Diagnostics.Stopwatch.StartNew()
        let words =
            if arm = "P" then
                let count = rolled.Places.Length
                let call (prompt: string) (ct: CancellationToken) =
                    task {
                        try
                            let! answer, _, _ = Llm.runJson<Words> engine.ArcWriter "placewords" (wordsSchema count) prompt ct
                            return answer
                        with error -> return Error $"transport: {error.Message}"
                    }
                (ArcStep.twice call (checkedWords count) (wordsRequest world rolled) ct).GetAwaiter().GetResult() |> Result.map Some
            else
                Ok None
        let wording = clock.Elapsed.TotalSeconds
        let arc =
            match words with
            | Error error -> Error $"words: {error}"
            | Ok words ->
                let added =
                    match arm, words with
                    | "P", Some words -> Some(settled world rolled words)
                    | "N", _ -> Some(offered rolled)
                    | _ -> None
                (ArcStep.twice writer.Spine (StoryArc.ofSpine world world.PartyLocation 0) (request world added) ct).GetAwaiter().GetResult()
        let line =
            {| World = id; Repeat = repeat; Arm = arm; Seconds = clock.Elapsed.TotalSeconds; Wording = wording
               Rolled = (if arm = "H" then [] else rolled.People |> List.map (fun who -> {| Name = who.Name; Pronouns = who.Pronouns |}))
               Places = (match words with Ok(Some words) -> words.Places | _ -> [])
               Trouble = (match words with Ok(Some words) -> Some(string words.Trouble) | _ -> None)
               Region = (match words with Ok(Some words) -> Some words.Region | _ -> None)
               Arc = Result.toOption arc
               Error = (match arc with Error error -> Some error | Ok _ -> None) |}
        File.AppendAllLines(Path.Combine(folder, "drafts.jsonl"), [ Json.serialize line ])
        printfn $"{DateTime.Now.ToLongTimeString()} {id} {repeat} {arm} {clock.Elapsed.TotalSeconds:F1} s (words {wording:F1})"
    printfn $"written: {folder}"
