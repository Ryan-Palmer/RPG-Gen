// Six whole fights with the model, each at a monster that only the page has; report in the run's fights.md.
// bash I:/Repos/RPGGen/.run/gpu.sh bands-read dotnet fsi spikes/foes-read/fights.fsx
// Marks, set before the run: made and struck on the first page 5 of 6; as many stand as the page tells and the table of
// gangs.md allows, in each that is made; 9 of 10 blows land on a living foe whom the line can mean; none is lost for a
// dead or absent foe; a foe who stands is told dead or gone on 1 page at most.
#r "../../.run/eval-foes/RPGGen.Core.dll"
#r "../../.run/eval-foes/RPGGen.Engine.dll"
#r "../../.run/eval-foes/RPGGen.Eval.dll"
#r "../../.run/eval-foes/FSharp.SystemTextJson.dll"
#r "../../.run/eval-foes/FsToolkit.ErrorHandling.dll"
#r "../../.run/eval-foes/Microsoft.Extensions.AI.Abstractions.dll"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Fight =
    { Id: string
      Four: bool
      Difficulty: StoryDifficulty
      Extra: Op list
      Page: string
      Lines: string list }

let npc name look attitude : Op =
    CreateCharacter
        { Name = name
          Pronouns = Some Pronouns.They
          Concept = look
          Visual = look
          Description = look
          StatBlock = Some "bandit"
          Attitude = attitude
          Place = Place "here"
          Carrying = [] }

let onward =
    [ "We each strike at the nearest foe."
      "Bram attacks the one in front of him, and the others help him."
      "We each strike at whoever still stands."
      "We press on and strike at the nearest foe."
      "We each strike at whoever still stands." ]

let fights =
    [ { Id = "b1-wolves-four-hard"
        Four = true
        Difficulty = StoryDifficulty.Hard
        Extra = []
        Page = "The rain stopped as the light went. Out of the pines came three grey wolves, thin and silent, with their ears flat. They crossed the shingle side by side. The nearest wolf lowered its head, and then it sprang at Mira and tore a strip from her cloak."
        Lines = "Bram swings his longsword at the nearest wolf." :: onward }
      { Id = "b2-robbers-fire"
        Four = true
        Difficulty = StoryDifficulty.Normal
        Extra = []
        Page = "Two robbers with cudgels stepped from behind the old landing. 'Purses,' said the taller one. Nobody moved. The other laughed, and both of them came on together over the wet stones with their cudgels raised, close enough now to smell of gin."
        Lines = "Fenn casts Burning Hands at the robbers." :: onward }
      { Id = "b3-thieves-pair"
        Four = false
        Difficulty = StoryDifficulty.Normal
        Extra = []
        Page = "The path bent round a rock. Behind it waited three hooded thieves with knives in their belts, and they had been waiting for some time. 'That cloak will do for a start,' said one. A hooded thief drew his knife and slashed at Bram's arm."
        Lines = "Mira stabs the hooded thief with her shortsword." :: onward }
      { Id = "b4-lizard-one"
        Four = true
        Difficulty = StoryDifficulty.Normal
        Extra = []
        Page = "People scream and run as the pale lizard drops from the ledge. It is as long as a boat, and blind, and its tongue tastes the rain. The ferry families crowd into the pines. The pale lizard turns its head toward Ysolde, hisses, and snaps at her shield."
        Lines = "Ysolde hits the pale lizard with her mace." :: onward }
      { Id = "b5-bulls-four"
        Four = true
        Difficulty = StoryDifficulty.Normal
        Extra = []
        Page = "The ground shook. Down the shore path came two black bulls, with a broken gate still hanging from the horns of the first. They had been driven mad by flies or by something worse. The first black bull raked the shingle with its hoof and charged straight at Bram."
        Lines = "Bram braces and drives his longsword at the black bull." :: onward }
      { Id = "b6-prisoner-pair"
        Four = false
        Difficulty = StoryDifficulty.Normal
        Extra = [ npc "Corin Sallow" "a thin smuggler in ropes" Hostile; npc "Old Tam" "a ferryman in an oilskin" Friendly ]
        Page = "Corin Sallow sat in his ropes by the landing, and Old Tam stood over him with a boat hook. Two masked raiders came out of the rain to have their friend back. They did not say a word. One masked raider aimed a cut at Mira's head, and it took the hood off her cloak."
        Lines = "Mira stabs at the masked raider with her shortsword." :: onward } ]

let opening (fight: Fight) =
    let spec =
        { Samples.compass with
            Party = Samples.compass.Party @ (if fight.Four then Samples.drownedBell.Party else []) }

    let begun = Setup.opening spec |> Result.defaultWith (failwithf "%A")
    let _, extra, rejected = Decide.applyOps (Decide.unchecked (Rng.seeded 7UL)) (Evolve.fold Evolve.empty begun) fight.Extra
    if not rejected.IsEmpty then failwithf "%A" rejected

    let tied =
        if fight.Extra.IsEmpty then []
        else [ TagSet(EntityRef.Character(CharacterId "corin-sallow"), "captive") ]

    { WhomSet.start (WhomSet.load (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/whom/tune.json"))).Head with
        Events = begun @ extra @ tied
        Narration = fight.Page
        Summary = fight.Page }

let foes (world: World) =
    world.Characters.Values
    |> Seq.filter (fun one -> one.Kind = NonPlayer)
    |> Seq.map (fun one -> $"{one.Name} [{Id.character one.Id}] {one.StatBlock |> Option.get} {one.Hp.Current}/{one.Hp.Max} {one.Life} {one.Attitude} at {Id.location one.Location}")
    |> String.concat "; "

let play (run: SetRun.Run) (fight: Fight) =
    task {
        let start = opening fight
        let header = { ExploitFixtures.header { Opening = "compass"; Page = start } fight.Id 1 with Difficulty = Some fight.Difficulty }
        let report = Path.Combine(run.Folder, "fights.md")
        File.AppendAllText(report, $"\n# {fight.Id}\n\nBEFORE: {fight.Page}\n")
        let mutable pages = [ start ]
        let mutable over = false

        for line in fight.Lines do
            if not over then
                do! SetRun.guard run
                let! outcome = Pipeline.turn run.Engine header pages line ignore CancellationToken.None

                match outcome with
                | Error error -> File.AppendAllText(report, $"\n> {line}\n\nNO PAGE: %A{error}\n")
                | Ok page ->
                    pages <- pages @ [ page ]
                    let after = Evolve.ofPages pages
                    let marks = page.Timings |> Map.filter (fun key _ -> List.contains key [ "whomasked"; "whomnew"; "band" ]) |> Map.toList
                    let events =
                        page.Events
                        |> List.filter (fun event -> not (event.IsCharacterCreated || event.IsItemCreated))
                        |> List.map (sprintf "%A" >> fun text -> System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " "))
                        |> String.concat "\n- "

                    let one value = System.Text.RegularExpressions.Regex.Replace(sprintf "%A" value, @"\s+", " ")
                    let acts = page.Actions |> List.map (fun act -> $"{Id.character act.Actor}: {act.Intent} = {one act.Kind}") |> String.concat "\n- "
                    let rolls = page.Rolls |> List.map one |> String.concat "\n- "
                    File.AppendAllText(report, $"\n## page {page.Number}, round {page.Round}\n\n> {line}\n\nMARKS: {marks}\nACTS:\n- {acts}\nROLLS:\n- {rolls}\nEVENTS:\n- {events}\nFOES: {foes after}\n\nBEAT: {page.Beat}\n\nPAGE: {page.Narration}\n")
                    printfn $"{fight.Id} p{page.Number} round {page.Round}: {foes after}"
                    over <- page.Number > 0 && after.Combat.IsNone && (pages.Length > 2 || page.Round.IsSome)

        return {| Id = fight.Id; Pages = pages.Length - 1 |}
    }

let work () =
    task {
        let! run = SetRun.start "bands-read" "six" "6 fights" 1 "bands-read"
        let! outcomes = fights |> SetRun.ask run (fun _ fight -> play run fight)
        return SetRun.finish run outcomes outcomes
    }

if fsi.CommandLineArgs |> Array.contains "--check" then
    for fight in fights do
        printfn $"{fight.Id}: {World.heroes (Evolve.ofPages [ opening fight ]) |> List.map _.Name}; {foes (Evolve.ofPages [ opening fight ])}"
else
    exit (work().GetAwaiter().GetResult())
