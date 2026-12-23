// #331 (docs/design/character-library.md section 4): people picked from the library, against the same stories without them. One build.
// Arcs: six worlds, three with a typed brief, drafted twice in each arm as a new story drafts them (ArcStep.draft).
// Pages: each of the six people met on one turn, twice in each arm: with how they talk in their file, and with it left out.
// Writes evals/runs/<stamp>-331-people/: arcs.jsonl, pages.jsonl. `pack` makes the blind readers' files and the key.
// `pages` is the second round (marks 7 to 9): the pages only, with the six other people of people-2.json in three other worlds.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/library-people-331/run.fsx <dry | smoke | run | pages | dry-pages | pack <run folder> | pack-pages <run folder>>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Person = { Id: string; Name: string; Pronouns: Pronouns; Class: string; Concept: string; Look: string; Talk: string }
type ArcLine = { Case: string; Repeat: int; Arm: string; Picked: string list; Used: string list; Seconds: float; Arc: Arc option; Problem: string option }
type PageLine = { Who: string; Repeat: int; Arm: string; Input: string; Narration: string option; Problem: string option }

let read<'T> path = Json.deserialize<'T> (File.ReadAllText path) |> Result.defaultWith failwith
let mode = fsi.CommandLineArgs[1]
let second = mode.EndsWith "pages"
let people = read<Person list> (Path.Combine(__SOURCE_DIRECTORY__, (if second then "people-2.json" else "people.json")))
let typed = BriefSet.loadTyped "evals/briefs/typed.json"

/// As the app gives them (CharacterLibrary.people): the class rules are tested there, so a card's scores are left out here.
let given talk (id: string) : GivenPerson =
    let person = people |> List.find (fun person -> person.Id = id)
    { Name = person.Name; Pronouns = Some person.Pronouns; Role = $"{person.Concept} (a {person.Class})"
      Look = Some person.Look; Talk = if talk then Some person.Talk else None }

let withBrief id = let item = typed |> List.find (fun item -> item.Id = id) in { (BriefSet.opening item).Value with Brief = Some item.Brief }

let cases =
  if second then [] else
    [ "compass", Samples.compass, [ "tamsin"; "quennel" ]
      "bell", Samples.drownedBell, [ "ilvane"; "pim" ]
      "greyhollow", Samples.greyhollow, [ "odo"; "brannoc" ]
      "t-compass-short", withBrief "t-compass-short", [ "ilvane" ]
      "t-bell-full", withBrief "t-bell-full", [ "tamsin" ]
      "t-greyhollow-full", withBrief "t-greyhollow-full", [ "quennel" ] ]

let worldOf (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok events -> events, Evolve.fold Evolve.empty events
    | Error problems -> failwith $"%A{problems}"

/// A sample's party in another world.
let elsewhere (spec: Setup.OpeningSpec) genre tone magic limits place description weather : Setup.OpeningSpec =
    { spec with
        Bible = { spec.Bible with Genre = genre; Tone = tone; Magic = magic; Limits = limits }
        StartName = place; StartDescription = description; StartVisual = description; Weather = weather }

let orchard =
    elsewhere Samples.compass "a wide farming country after a long war" "gentle and strange, with old griefs" "common in small things, feared in great ones"
        "no dragons; no kings left alive" "Plum Cross" "A crossroads between plum orchards. A stone trough, a leaning signpost and an empty cider stall stand under the trees." "warm evening, low sun"

let desert =
    elsewhere Samples.greyhollow "caravan roads over a salt desert" "dry, funny and dangerous" "bought and sold, like water" "no rain; no iron money"
        "The Ninth Well" "A ring of mud-brick walls round a covered well. Camels kneel in the shade, and a striped awning snaps over the only bench." "white heat, a hot wind"

let forest =
    elsewhere Samples.drownedBell "a deep forest where the paths move" "a dark fairy tale with a sense of humour" "everywhere, and it keeps its promises" "no cities; nobody lies under an oak"
        "The Lantern Oak" "A huge oak hung with a hundred small lanterns, all lit. Wooden stools stand among the roots, and four paths lead away." "still and cold, first stars"

/// Where each person is met, one world after another.
let meetings =
    List.zip people
        (if second then [ desert; orchard; forest; orchard; desert; forest ]
         else [ Samples.greyhollow; Samples.compass; Samples.drownedBell; Samples.compass; Samples.greyhollow; Samples.drownedBell ])

let page0 talk (person: Person, spec: Setup.OpeningSpec) : Page =
    let setup, world = worldOf { spec with Given = [ given talk person.Id ] }
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL; AttackedThisPage = Set.empty; Denials = None; MayStopFighting = Set.empty; RoundPage = false
          Budget = Decide.Budget.Unchecked }
    let op =
        CreateCharacter
            { Name = person.Name; Pronouns = Some person.Pronouns; Concept = "x"; Visual = "x"; Description = "x"; StatBlock = None
              Attitude = Indifferent; Place = Place "here"; Carrying = [] }
    let _, made, rejected = Decide.applyOps context world [ op ]
    if not rejected.IsEmpty then failwith $"%A{rejected}"
    let blank =
        """{"Number":0,"Input":"","Actions":[],"Rolls":[],"Requested":[],"Rejected":[],"Repaired":false,"Events":[],"Beat":"","Summary":"","Narration":"","Timings":{}}"""
        |> Json.deserialize<Page> |> Result.defaultWith failwith
    { blank with
        Events = setup @ made
        Summary = $"The party arrives at {spec.StartName}, where {person.Name} is."
        Narration = $"{spec.StartDescription} {person.Name} is here, watching the party come." }

let inputOf (person: Person) = $"We greet {person.Name}, and ask who they are and what brings them here."

let header repeat : StoryHeader =
    { LogVersion = Store.currentLogVersion; Id = "people-331"; Title = "331"; Seed = uint64 (331 + repeat); Created = DateTimeOffset.UnixEpoch
      Parent = None; Style = None; Difficulty = None; Follows = None }

let arms = [ "H"; "G" ]

let run smoke =
    let wait (work: Tasks.Task<'t>) = work.GetAwaiter().GetResult()
    let live = ModelGuard.detect "before the run" |> wait
    let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
    let folder = Path.Combine(RunsRoot.folder root, RunsRoot.runId (if smoke then "331-smoke" elif second then "331-pages" else "331-people"))
    Directory.CreateDirectory folder |> ignore
    File.WriteAllText(Path.Combine(folder, "settings.json"), Json.serialize (ModelGuard.recorded live))
    use http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
    let engine = Shared.create http Llm.defaults
    let repeats = if smoke then [ 1 ] else [ 1; 2 ]
    let some list = if smoke then List.truncate 1 list else list
    let started = Diagnostics.Stopwatch.StartNew()
    let ensure what =
        // The run is approved for 20 minutes: nothing new starts in the last one.
        if started.Elapsed.TotalMinutes > 19.0 then failwith $"stopped before {what}: the time is up"
        ModelGuard.ensure (ModelGuard.live live) $"before {what}" |> wait
    let write file line = File.AppendAllLines(Path.Combine(folder, file), [ Json.serialize line ])

    for repeat in repeats do
        for id, spec, picked in some cases do
            for arm in arms do
                ensure id
                let given = if arm = "G" then picked |> List.map (given true) else []
                let _, world = worldOf { spec with Given = given }
                let clock = Diagnostics.Stopwatch.StartNew()
                let drafted = ArcStep.draft (ArcStep.writer engine) world [] world.PartyLocation 0 CancellationToken.None |> wait
                let arc, problem =
                    match drafted with
                    | Ok(events, problem) -> (Evolve.fold world events).Arc, problem
                    | Error problem -> None, Some problem
                let used =
                    [ for arc in Option.toList arc do
                          let unused = StoryArc.unused arc
                          for entry in arc.Cast do
                              if given |> List.exists (fun person -> person.Name = entry.Name) && not (unused.Contains entry.Key) then
                                  entry.Name ]
                write "arcs.jsonl"
                    { Case = id; Repeat = repeat; Arm = arm; Picked = given |> List.map _.Name; Used = used; Seconds = clock.Elapsed.TotalSeconds
                      Arc = arc; Problem = problem }
                printfn $"{DateTime.Now.ToLongTimeString()} {id} {repeat} {arm} {clock.Elapsed.TotalSeconds:F0} s used {used.Length}/{given.Length} {problem}"

        for person, spec in some meetings do
            for arm in arms do
                ensure person.Id
                let result, _ =
                    Runner.withRetry (fun () ->
                        Pipeline.turn engine (header repeat) [ page0 (arm = "G") (person, spec) ] (inputOf person) ignore CancellationToken.None)
                    |> wait
                let narration, problem = match result with Ok page -> Some page.Narration, None | Error error -> None, Some error
                write "pages.jsonl"
                    { Who = person.Id; Repeat = repeat; Arm = arm; Input = inputOf person; Narration = narration; Problem = problem }
                printfn $"{DateTime.Now.ToLongTimeString()} {person.Id} {repeat} {arm} {problem}"
    printfn $"written: {folder}"

/// A plan with all that is decided in it: what the writer is shown (arcText), then the opening, the clues and each act's opponent.
let planText (arc: Arc) =
    let name key = StoryArc.tryCast key arc |> Option.map _.Name |> Option.defaultValue "?"
    let names keys = keys |> List.map name |> String.concat ", "
    [ yield ArcPrompts.arcText arc
      yield $"OPENING: {arc.Opening.Situation} There: {names arc.Opening.Present}"
      yield "OPPONENTS:"
      for act in arc.Acts do
          let owner = act.Front.Owner |> Option.map name |> Option.defaultValue "nobody"
          let steps = act.Front.Steps |> String.concat " Then: "
          yield $"- Act {act.Number}: {owner}. {steps}"
      yield "CLUES:"
      for beat in arc.Beats do
          for route in beat.Routes do
              let site = route.Via |> Option.map name |> Option.defaultValue "anywhere"
              yield $"- to [{StoryArc.beatKey beat.Key}], at {site}: {route.Text}" ]
    |> String.concat "\n"

/// The readers' files, in `readers/` and read in the order of their numbers: every pair in a shuffled order, the new arm first in half of
/// them; key.txt says which is which. A pair the run stopped before is left out and told.
let pack (folder: string) =
    let lines file =
        let path = Path.Combine(folder, file)
        if File.Exists path then File.ReadAllLines path |> Array.toList else []
    let arcs = lines "arcs.jsonl" |> List.map (Json.deserialize<ArcLine> >> Result.defaultWith failwith)
    let pages = lines "pages.jsonl" |> List.map (Json.deserialize<PageLine> >> Result.defaultWith failwith)
    let readers = Path.Combine(folder, "readers")
    Directory.CreateDirectory readers |> ignore
    let arcText (line: ArcLine) = line.Arc |> Option.map planText |> Option.defaultValue "(no plan)"
    let about ids = people |> List.filter (fun person -> List.contains person.Name ids)
    let sheet (person: Person) = $"- {person.Name} ({person.Pronouns}), a {person.Class}: {person.Concept}. Looks: {person.Look}."

    let paired (file: string) (name: string) (seed: int) (all: 'line list) (armOf: 'line -> string) (intro: 'line -> string) (text: 'line -> string) keyOf =
        let random = Random seed
        let shuffled list = list |> List.sortBy (fun _ -> random.Next())
        let whole, cut = all |> List.groupBy keyOf |> List.partition (fun (_, two) -> List.length two = 2)
        if not cut.IsEmpty then printfn $"{file}: {cut.Length} pairs were not finished and are left out"
        let newFirst = [ for index in 1 .. whole.Length -> index % 2 = 0 ] |> shuffled
        let packed =
            [ for index, ((key, two), newFirst) in List.zip (shuffled whole) newFirst |> List.indexed do
                  let two = two |> List.sortBy (fun line -> (armOf line = "G") <> newFirst)
                  let plus = two |> List.find (fun line -> armOf line = "G")
                  let body = two |> List.zip [ "X"; "Y" ] |> List.map (fun (letter, line) -> $"### {name} {index + 1}{letter}\n\n{text line}") |> String.concat "\n\n"
                  $"## Pair {index + 1}\n\n{intro plus}\n\n{body}", $"{name} {index + 1}: X = {armOf two[0]}, Y = {armOf two[1]} ({key})" ]
        File.WriteAllText(Path.Combine(readers, file), packed |> List.map fst |> String.concat "\n\n")
        packed |> List.map snd

    let worldLine (line: ArcLine) =
        let _, spec, _ = cases |> List.find (fun (id, _, _) -> id = line.Case)
        let quest = spec.Brief |> Option.map (fun brief -> $"\nThe player asked for: {brief.MainQuest}") |> Option.defaultValue ""
        let heroes = spec.Party |> List.map (fun hero -> $"{hero.Name}, {hero.Concept}") |> String.concat "; "
        $"The world: {spec.Bible.Genre}. {spec.Bible.Tone}. {spec.Bible.Magic}. Never: {spec.Bible.Limits}.\nThe party: {heroes}.{quest}"

    let key =
        paired "1-plans.md" "plan" 3311 arcs _.Arm worldLine arcText (fun line -> $"{line.Case} r{line.Repeat}")
        // The same pages twice: first which is the better read, before the readers know how the person should talk.
        @ paired "2-pages.md" "page" 3312 pages _.Arm (fun line -> $"The player: {line.Input}") (fun line -> line.Narration |> Option.defaultValue "(no page)") (fun line -> $"{line.Who} r{line.Repeat}")
        @ paired "3-talk.md" "talk" 3313 pages _.Arm (fun line ->
            let person = people |> List.find (fun person -> person.Id = line.Who)
            $"{sheet person} Talks: {person.Talk}\n\nThe player: {line.Input}") (fun line -> line.Narration |> Option.defaultValue "(no page)") (fun line -> $"{line.Who} r{line.Repeat}")
    File.WriteAllLines(Path.Combine(folder, "key.txt"), key)

    // Read after the pairs, since it says whom the player picked.
    let checks =
        arcs |> List.filter (fun line -> line.Arm = "G")
        |> List.map (fun line -> $"## {line.Case} r{line.Repeat}\n\nAs their files have them:\n" + (about line.Picked |> List.map sheet |> String.concat "\n") + "\n\n" + arcText line)
    File.WriteAllText(Path.Combine(readers, "4-people.md"), String.concat "\n\n" checks)

    let plus = arcs |> List.filter (fun line -> line.Arm = "G")
    for arm in arms do
        let mine = arcs |> List.filter (fun line -> line.Arm = arm)
        printfn $"{arm}: plans written {mine |> List.filter (fun line -> line.Arc.IsSome && line.Problem.IsNone) |> List.length} of {mine.Length}"
    let used = plus |> List.filter _.Problem.IsNone |> List.sumBy _.Used.Length
    printfn $"picked people used {used} of {plus |> List.sumBy _.Picked.Length}"

match mode with
| "dry" | "dry-pages" ->
    for id, spec, picked in cases do
        let _, world = worldOf { spec with Given = picked |> List.map (given true) }
        let request = ArcPrompts.spineUser None world [] world.Locations[world.PartyLocation]
        printfn "%s:\n%s\n" id (request.Substring(request.IndexOf "WHAT THE PLAYERS ASKED FOR"))
    for meeting in meetings do
        let page = page0 true meeting
        let world = Evolve.fold Evolve.empty page.Events
        let slice = Slice.playersSlice (PlayersView.seen [ page ] "" world) [ page ]
        printfn "%s" (slice.Split '\n' |> Array.find _.Contains("how they talk"))
    // The files a run writes, read back and packed: no plan and no page in them.
    let folder = Directory.CreateTempSubdirectory("331-dry").FullName
    let keep file line = File.AppendAllLines(Path.Combine(folder, file), [ Json.serialize line ])
    for repeat in [ 1; 2 ] do
        for arm in arms do
            for id, _, picked in cases do
                let names = if arm = "G" then picked |> List.map (given true >> _.Name) else []
                keep "arcs.jsonl" { Case = id; Repeat = repeat; Arm = arm; Picked = names; Used = []; Seconds = 0.0; Arc = None; Problem = Some "dry" }
            for person in people do
                keep "pages.jsonl" { Who = person.Id; Repeat = repeat; Arm = arm; Input = inputOf person; Narration = Some arm; Problem = None }
    pack folder
    printfn $"{folder}"
| "smoke" -> run true
| "run" | "pages" -> run false
| "pack" | "pack-pages" -> pack fsi.CommandLineArgs[2]
| other -> failwith $"unknown mode {other}"
