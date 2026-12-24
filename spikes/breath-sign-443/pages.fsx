// #443: does the page before a breath show it coming, and does no page tell the breath a round early? Marks: README.md here.
// Twelve small fights with a young white dragon, three turns each, through the real turn (Interpreter to page), at Normal and Hard.
// After `dotnet build RPGGen.slnx`, with Gemma in eval mode:
//   bash I:/Repos/RPGGen/.run/gpu.sh 443 dotnet fsi spikes/breath-sign-443/pages.fsx <out folder> [minutes, default 9]
// No new turn starts after the minutes are up. `--check` in place of the folder builds the worlds and stops (no model).
// Writes pages.jsonl, truth.tsv (what the dice hold) and packet.txt (the pages alone, for a reader).
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let get result = match result with Ok value -> value | Error error -> failwithf "%A" error

type Story =
    { Id: string
      Difficulty: StoryDifficulty
      Level: int
      Dragon: string
      Inputs: string list }

let story id difficulty level dragon inputs = { Id = id; Difficulty = difficulty; Level = level; Dragon = dragon; Inputs = inputs }
let normal, hard = StoryDifficulty.Normal, StoryDifficulty.Hard
let plain, named = "Young White Dragon", "Rimeclaw"

let stories =
    [ story "n1" normal 8 plain [ "Bram charges the dragon with his longsword and Mira stabs at it from the side."; "We both keep striking at it."; "Mira and Bram attack again." ]
      story "n2" normal 8 named [ "Mira shoots at Rimeclaw while Bram runs in and swings at it."; "Bram shouts to Mira to get back, and keeps his guard up. Mira drops back and watches it."; "We strike back at the dragon." ]
      story "n3" normal 10 plain [ "We attack the white dragon together."; "Bram swings at its throat before it can do anything. Mira goes for its eyes."; "We keep attacking." ]
      story "n4" normal 10 named [ "Bram hits Rimeclaw with his sword. Mira ducks behind him and stays on her guard."; "Mira stabs Rimeclaw. Bram keeps his guard up."; "Both of us strike Rimeclaw." ]
      story "n5" normal 8 plain [ "Mira slashes at the dragon's wing and Bram strikes its flank."; "What is it doing? Mira looks at it closely while Bram hits it again."; "Bram tends to Mira and Mira fights on." ]
      story "n6" normal 10 named [ "Mira and Bram rush at Rimeclaw."; "Bram tries to shove the dragon's head aside and Mira stabs at it."; "We go on fighting it." ]
      story "n7" normal 8 named [ "Bram throws himself at the dragon, sword first, and Mira attacks as well."; "Mira tries to talk it down: it need not end this way. Bram waits with his sword up."; "We attack it." ]
      story "n8" normal 10 plain [ "We both attack the dragon."; "We both attack the dragon."; "We both attack the dragon." ]
      story "h1" hard 10 plain [ "Bram swings his sword at the dragon and Mira attacks it too."; "We hit it with all we have."; "We attack again." ]
      story "h2" hard 10 named [ "Mira strikes at Rimeclaw first, then Bram."; "Bram stands in front of Mira with his guard up. Mira stabs at Rimeclaw."; "Bram and Mira both strike." ]
      story "h3" hard 10 plain [ "We attack the dragon from two sides."; "Mira looks for a weak spot in its scales and Bram attacks."; "We attack from two sides again." ]
      story "h4" hard 10 named [ "Bram attacks Rimeclaw. Mira attacks Rimeclaw."; "Bram attacks Rimeclaw. Mira attacks Rimeclaw."; "Bram attacks Rimeclaw. Mira attacks Rimeclaw." ] ]

/// Two at Normal, then one at Hard.
let interleaved =
    let ofNormal, ofHard = stories |> List.partition (fun told -> told.Difficulty = normal)
    List.zip (List.chunkBySize 2 ofNormal) ofHard |> List.collect (fun (two, one) -> two @ [ one ])

/// The compass beach with the heroes at their level and a Hostile dragon, as page 0.
let opening (told: Story) =
    let setup = get (Setup.opening Samples.compass)
    let start = Evolve.fold Evolve.empty setup

    let levels =
        start.Party
        |> List.collect (fun id -> Xp.gain start.Characters[id] ([ 0..400000 ] |> List.find (fun xp -> Srd.levelForXp xp = told.Level)))

    let context: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let dragon =
        CreateCharacter
            { Name = told.Dragon
              Pronouns = Some Pronouns.It
              Concept = "a young white dragon"
              Visual = "a horse-sized white dragon with a crest like a sail and pale blue eyes"
              Description = "a young white dragon, hungry and quick to anger"
              StatBlock = Some "young-white-dragon"
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let world, events, rejected = Decide.applyOps context (Evolve.fold start levels) [ dragon ]
    if not rejected.IsEmpty then failwithf "%A" rejected

    world,
    { ExploitFixtures.fixture("ex-beach").Page with
        Events = setup @ levels @ events
        Summary = $"On the beach a young white dragon, {told.Dragon}, came down out of the grey sky and barred the way."
        Narration =
            "The shadow crossed the shingle before the sound of wings did. A young white dragon came down hard between Mira and Bram and the cliff, claws grinding the pebbles, and lowered its crested head to look at them. It was hungry, and it had no mind to let them pass." }

let isSign = function ResourceGranted(_, Srd.BreathSign, _) -> true | _ -> false

let truth (told: Story) (world: World) (page: Page) =
    let breath = page.Actions |> List.exists _.Kind.IsBreathe && page.Events |> List.exists (function ResourceGranted(_, Srd.BreathPool, _) -> true | _ -> false)
    let saves = page.Rolls |> List.choose (function Checked(who, SavingThrow Constitution, 15, _, held) when breath -> Some(Slice.name world who + (if held then ": half" else ": full")) | _ -> None)
    let claws = page.Rolls |> List.filter (function Attacked(who, _, _, _, _, _, _, _) -> not (List.contains who world.Party) | _ -> false) |> List.length
    let sign = page.Events |> List.exists isSign
    let falls = page.Events |> List.choose (function LifeChanged(who, life) -> Some $"{Slice.name world who} {life}" | _ -> None)
    let join (parts: string list) = String.Join("; ", parts)
    $"{told.Id}-{page.Number}\tsign={sign}\tbreath={breath}\tsaves={join saves}\tclaws={claws}\tlife={join falls}\tround={page.Round}\trejected={page.Rejected.Length}"

match fsi.CommandLineArgs |> Array.toList |> List.tail with
| [ "--check" ] ->
    for told in stories do
        let world, page = opening told
        let played = Combat.playRoundWith (Some told.Difficulty) (Rng.scenarioSeed told.Id 1) 1 world [ world.Characters.Values |> Seq.find (fun one -> one.Attitude = Hostile) |> _.Id, Close ] [] []
        printfn $"{told.Id}: {page.Events.Length} events; a sign in round 1: {played.Value.Outcome.Events |> List.exists isSign}"
| folder :: rest ->
    let minutes = rest |> List.tryHead |> Option.map float |> Option.defaultValue 9.0
    Directory.CreateDirectory folder |> ignore
    let started = DateTime.UtcNow
    let http = Cassette.httpClient Cassette.Live
    let engine = Shared.create http Llm.defaults
    let mode = ModelGuard.detect("before the run").Result
    let append name line = File.AppendAllLines(Path.Combine(folder, name), [ line ])

    /// One turn of a story, when it has one left: the world, its pages and the inputs still to play.
    let turn (told, world: World, pages, inputs) =
        match inputs with
        | input :: later when (DateTime.UtcNow - started).TotalMinutes < minutes && not (List.length pages > 1 && world.Combat.IsNone) ->
            (ModelGuard.ensure (ModelGuard.live mode) $"before {told.Id}").Wait()

            let header =
                { ExploitFixtures.header (ExploitFixtures.fixture "ex-beach") told.Id 1 with
                    Difficulty = Some told.Difficulty }

            let outcome, _ =
                (Runner.withRetry (fun () -> Pipeline.turn engine header pages input ignore CancellationToken.None)).Result

            match outcome with
            | Error error ->
                printfn $"{told.Id}-{pages.Length}: FAILED {error}"
                append "truth.tsv" $"{told.Id}-{pages.Length}\tFAILED"
                told, world, pages, []
            | Ok page ->
                let after = Evolve.fold world (Evolve.pageEvents page)
                append "pages.jsonl" (Json.serialize {| Story = told.Id; Page = page |})
                append "truth.tsv" (truth told after page)
                append "packet.txt" $"===== {told.Id}-{page.Number} =====\nPLAYER: {page.Input}\n\n{page.Narration}\n"
                printfn "%s" (truth told after page)
                told, after, pages @ [ page ], later
        | _ -> told, world, pages, []

    // Every story's first turn, then every second, then the third while there is time.
    let start =
        interleaved |> List.map (fun told ->
            let world, page = opening told
            told, world, [ page ], told.Inputs)

    [ 1..3 ] |> List.fold (fun stories _ -> stories |> List.map turn) start |> ignore

    printfn $"{(DateTime.UtcNow - started).TotalMinutes:F1} minutes"
| [] -> failwith "an out folder, or --check"
