// Suspicions about a new monster that is then a band. No model. dotnet fsi spikes/foes-read/probe.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FsToolkit.ErrorHandling.dll"
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let opening = Setup.opening Samples.compass |> Result.defaultWith (failwithf "%A")
let two = Evolve.fold Evolve.empty opening
let hero = two.Characters[CharacterId "bram"]
let names = [ "cora"; "kell" ]
// Four heroes: two more like Bram.
let four =
    names
    |> List.fold (fun (w: World) n ->
        let id = CharacterId n
        { w with Characters = w.Characters.Add(id, { hero with Id = id; Name = n }); Party = w.Party @ [ id ] }) two
let start = { four with Characters = four.Characters |> Map.filter (fun id c -> c.Kind = PlayerCharacter) }

let page text = [ { WhomSet.start (WhomSet.load (System.IO.Path.Combine(__SOURCE_DIRECTORY__, "../../evals/whom/tune.json"))).Head with Events = []; Narration = text } ]

let show title whom name block text =
    let pages = page text
    let spec = { WhomBlow.made whom name (WhomBlow.lookFrom text name) Pronouns.It with StatBlock = Some block }
    let blow: PlannedAction = { Actor = CharacterId "bram"; Intent = "Bram strikes at it"; Kind = Attack(CharacterId "nobody", None) }
    match WhomBlow.bringNew 7UL 1 Encounter.defaultTier pages start [ 0, blow ] [ blow ] (CreateCharacter spec) with
    | None -> printfn $"{title}: NOT MADE"
    | Some(events, acts) ->
        let now = Evolve.fold start events
        let gathered = Combat.gathering (Some StoryDifficulty.Normal) 7UL 1 pages true now acts
        let after = Evolve.fold now gathered
        let told = match after.Bands with [ b ] -> World.bandMembers b |> List.map (World.characterName after) |> String.concat ", " | _ -> "-"
        printfn $"{title}\n   look: {spec.Visual}\n   band: {told}\n   {Bands.told after gathered}"

let P, C = WhomBlow.NewPerson, WhomBlow.NewCreature
show "1 one lizard, people run" C "Pale Lizard" "wolf" "Rain fell. People scream and run as the pale lizard drops from the roof. The lizard snaps at Bram."
show "2 one thing, rats flee" C "Bloated Thing" "wolf" "Rats scatter as the bloated thing climbs out of the well. It comes at Bram."
show "3 one knight, guards watch" P "Masked Duellist" "bandit" "The guards laugh and make way for the masked duellist. The masked duellist lunges."
show "4 three bulls" C "Black Bull" "wolf" "Dust rose in the lane. Three black bulls came round the bend. The first bull lowered its head at Bram."
show "5 wolves, sentence begins otherwise" C "Grey Wolf" "wolf" "Out of the trees come three grey wolves. The nearest grey wolf leaps at Mira."
show "6 robbers begins otherwise" P "Hooded Robber" "bandit" "From the ditch rise three hooded robbers. A hooded robber swings at Bram."
show "7 two robbers" P "Two Robbers with Cudgels" "bandit" "Two robbers with cudgels step out."
show "8 geese" C "Toothed Hooked Geese" "wolf" "Three geese with toothed, hooked beaks come hissing."
show "9 yellow eyes" C "Yellow Eyes" "wolf" "Two yellow eyes open in the dark, and the thing behind them springs."
show "10 the eyes" C "Eyes in the Reeds" "wolf" "Two eyes in the reeds blink, and something heavy rushes at Mira."
show "11 rock hands" C "Hands of Stone" "animated-armor" "Two hands of stone rise and grip Bram."
show "12 three dogs" C "Wild Dogs" "wolf" "Three wild dogs come over the snow at Mira."
show "13 beetles" C "Horned Beetles" "giant-crab" "Three horned beetles crawl out of the wall. They bite at Mira."
show "14 single among guards" P "Tall Assassin" "bandit" "Three guards lie asleep. The tall assassin steps over them, and strikes at Bram."
show "15 dead bandits" P "Scarred Bandit" "bandit" "Two bandits hang from the oak, long dead. The scarred bandit under them swings at Bram."
show "16 lizard, wolves far off" C "Pale Lizard" "wolf" "Two wolves howl far away. The pale lizard drops on Bram."
show "17 three-headed dog" C "Three-Headed Dog" "wolf" "A three-headed dog bursts from the cave. Three heads snap at Bram, and the dog howls."
show "18 dog, three heads" C "Black Dog" "wolf" "The black dog has three heads. Two of its jaws close on Bram."
