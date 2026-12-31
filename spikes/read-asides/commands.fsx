// Every typed command, with right, wrong and missing words, in every state of a small world: what it becomes, or how it is
// refused. No model.
//   dotnet build tests/RPGGen.Core.Tests, then: dotnet fsi spikes/read-asides/commands.fsx
#I "../../tests/RPGGen.Core.Tests/bin/Debug/net11.0"
#r "FsToolkit.ErrorHandling.dll"
#r "Expecto.dll"
#r "RPGGen.Core.dll"
#r "RPGGen.Core.Tests.dll"
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let mira, bram, wolf = CharacterId "mira", CharacterId "bram", CharacterId "wolf"

let change id (update: Character -> Character) (world: World) =
    { world with Characters = world.Characters.Add(id, update world.Characters[id]) }

let down (character: Character) = { character with Life = Down; Hp = { character.Hp with Current = 0 } }
let dead (character: Character) = { character with Life = Dead; Hp = { character.Hp with Current = 0 } }
let asleep (character: Character) = { character with Conditions = character.Conditions.Add(Unconscious, None) }

let fighting (world: World) =
    let combatant id side initiative zone = { Id = id; Side = side; Initiative = initiative; Zone = zone }

    { world with
        Combat =
            Some
                { Round = 1
                  Order =
                    [ combatant mira PartySide 15 None
                      combatant wolf FoeSide 12 (Some Close)
                      combatant bram PartySide 8 None ]
                  Timers = []
                  StartedOnPage = 1
                  Fled = None
                  Edges = None } }

let noWays (world: World) =
    let here = world.Locations[world.PartyLocation]
    { world with Locations = world.Locations.Add(here.Id, { here with Exits = [] }) }

let shut (world: World) =
    let here = world.Locations[world.PartyLocation]
    { world with
        Locations =
            world.Locations.Add(here.Id, { here with Exits = here.Exits |> List.map (fun exit -> { exit with Tags = exit.Tags.Add "locked" }) }) }

let states =
    [ "peace", world
      "peace, no ways", noWays world
      "peace, shut way", shut world
      "peace, Mira down", change mira down world
      "peace, all down", world |> change mira down |> change bram down
      "peace, all asleep", world |> change mira asleep |> change bram asleep
      "peace, all dead", world |> change mira dead |> change bram dead
      "fight", fighting world
      "fight, no ways", fighting (noWays world)
      "fight, shut way", fighting (shut world)
      "fight, Mira down", world |> change mira down |> fighting
      "fight, all down", world |> change mira down |> change bram down |> fighting ]

let lines =
    [ "/"; "//"; "/ rest"; "/rest"; "/rest short"; "/rest long"; "/rest short rest"; "/rest a while"; "/REST LONG"; "/rest\nlong"; "/rest long."
      "/go"; "/go north"; "/go cave"; "/go to the cave"; "/go back"
      "/attack"; "/attack wolf"; "/attack the wolf"; "/attack wolf with"; "/attack wolf with banana"; "/attack bram"; "/attack tam"; "/attack mira"; "/attack me"
      "/attack goblin"; "/attack door"; "/attack wolf, bram: /dodge"; "/attack wolf bram: /dodge"
      "/spare"; "/spare wolf"; "/spare wolf with shortbow"; "/spare tam"; "/spare goblin"
      "/use"; "/use banana"; "/use rope"; "/use rope on"; "/use rope on wolf"; "/use rope on banana"
      "/give"; "/give rope"; "/give rope bram"; "/give rope to"; "/give rope to bram"; "/give rope to goblin"; "/give 5 gold to bram"; "/give banana to bram"
      "/check"; "/check cooking"; "/check stealth"; "/check s"; "/check stealth for goblin"; "/check stealth for bram"; "/check strength"; "/check thieves' tools"
      "/say"; "/say hello"; "/say bram hello"; "/say bram \"hello\""; "/say goblin \"hello\""; "/say \"hello\""; "/say bram \"\""; "/say mira \"hello\""
      "/recruit"; "/recruit tam"; "/recruit bram"; "/recruit wolf"; "/recruit goblin"; "/recruit tam with stealth"; "/recruit tam by goblin"
      "/dodge"; "/dodge bram"; "/flee"; "/flee north"; "/flee cave"; "/yield"; "/yield please"; "/pay"; "/pay 5"
      "/power"; "/power second wind"; "/power flying"; "/surge wolf"; "/stun wolf"; "/reckless wolf"; "/aim wolf"
      "/trade"; "/trade tam"; "/cast light"; "/cast"; "/help"; "/talk tam"; "/look"; "/inventory"; "/ask"; "/ask who is tam?"; "/buy rope"; "/roll 20"; "/undo"; "/wait"; "/sleep"; "/hide"
      "bram: /dodge"; "goblin: /dodge"; "bram: /check stealth"; "bram: attack wolf"; "/attack wolf; bram: /dodge"; "/attack wolf; /dodge"; "/attack wolf; bram: guard"; "/attack wolf;"; ";"
      "/attack wolf; bram: /flee cave"; "/dodge; bram: /ask who?" ]

let shown =
    function
    | None -> "free text"
    | Some(Error reason) -> "NO  " + reason
    | Some(Ok actions) ->
        "ok  "
        + (actions
           |> List.map (fun (action: PlannedAction) -> $"{Id.character action.Actor}: {action.Intent} [{(string action.Kind).Split('\n')[0]}]")
           |> String.concat " | ")

let only = fsi.CommandLineArgs |> Array.tryItem 1

for line in lines do
    states
    |> List.filter (fun (state, _) -> only |> Option.forall ((=) state))
    |> List.map (fun (state, world) -> (try shown (Commands.ofInput world line) with error -> "THREW " + error.Message), state)
    |> List.groupBy fst
    |> List.iter (fun (what, states) -> printfn "%-34s %s\n%-34s    <- %s" (line.Replace("\n", "\\n")) what "" (states |> List.map snd |> String.concat "; "))
