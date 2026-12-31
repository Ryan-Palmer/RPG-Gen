// What a cast begun outside a fight leaves behind: a second cast, a fall, the clock, a rest, and a fight that starts. No model.
//   dotnet build src/RPGGen.Eval, then: dotnet fsi spikes/read-magic/sequences.fsx
#load "world.fsx"
open RPGGen.Core
open World

let slots (world: World) =
    world.Characters[cass].Resources |> Map.toList |> List.filter (fst >> Spellcasting.isSlotPool) |> List.sumBy (fun (_, pool) -> pool.Current)
let state (world: World) =
    let on = [ for person in world.Characters.Values do for held in Active.all person do match held.Feature with Spelled(key, _) -> $"{key} on {Id.character person.Id}" | _ -> () ]
    let held = world.Characters[cass].Concentration |> Option.map _.Spell |> Option.defaultValue "nothing"
    $"""holds {held}; {String.concat ", " on}; slots {slots world}; fight {world.Combat |> Option.map _.Round}"""
let act who intent kind = { Actor = CharacterId who; Intent = intent; Kind = kind }
let cast spell targets = act "cass" $"Cass casts {spell} on {targets}" (Cast(SpellId spell, targets |> List.map CharacterId))
let play world actions =
    let done' = Mechanics.run (Rng.seeded 7UL) world actions
    for roll in done'.Rolls do match roll with Refused(_, why) -> printfn "   refused: %s" why | _ -> ()
    done'.World
let after minutes world = Evolve.fold world (Clock.advanceTime world minutes)
let tell name world = printfn "%-62s %s" name (state world)

for key, level, spell, target in [ "warlock", 5, "hex", "wolf"; "cleric", 5, "bless", "bram"; "cleric", 1, "guidance", "bram"; "bard", 5, "hold-person", "guard" ] do
    let world = worldOf key level
    printfn "\n## %s by a %s of level %d (slots %d)" spell key level (slots world)
    let on = play world [ cast spell [ target ] ]
    tell "cast" on
    tell "after 1 minute" (after 1 on)
    tell "after 61 minutes" (after 61 on)
    let hurt who amount (world: World) =
        let events = Harm.damageRolled (Rng.fixedRolls [ 1 ]) world false world.Characters[CharacterId who] amount Fire "a fall"
        Evolve.fold world events
    tell "felled by damage" (hurt "cass" 200 on)
    tell "a short rest" (Evolve.fold on (Rest.rest (Rng.fixedRolls [ 3 ]) on ShortRest))
    tell "a long rest" (Evolve.fold on (Rest.rest (Rng.fixedRolls [ 3 ]) on LongRest))
    let other = if key = "warlock" then "hold-person" else spell
    tell $"then {other} again" (play on [ cast other [ (if other = "hold-person" then "guard" else "bram") ] ])
    let strike = act "bram" "Bram strikes the wolf" (Attack(CharacterId "wolf", None))
    let foes = Combat.partyAttacks 1UL 3 on [ strike ] |> Combat.startingFoes on
    match Combat.playRoundWith None 1UL 3 on foes [] [ strike ] with
    | Some round -> tell "a fight starts on the next page: after its round" round.Outcome.World
    | None -> printfn "no fight"
    let both = [ strike; cast spell [ target ] ]
    let foes = Combat.partyAttacks 1UL 3 world both |> Combat.startingFoes world
    match Combat.playRoundWith None 1UL 3 world foes [] both with
    | Some round -> tell "cast on the page that starts the fight" round.Outcome.World
    | None -> printfn "no fight"

printfn "\n## the features outside a fight"
for key, level, feature, target in
    [ "bard", 1, "bardic-inspiration", Some "bram"; "bard", 1, "bardic-inspiration", None; "bard", 1, "bardic-inspiration", Some "cass"
      "paladin", 1, "lay-on-hands", Some "bram"; "paladin", 1, "lay-on-hands", None; "paladin", 3, "divine-sense", None
      "cleric", 2, "divine-spark", Some "guard"; "cleric", 2, "divine-spark", Some "wolf"; "cleric", 2, "turn-undead", None
      "sorcerer", 1, "innate-sorcery", None; "warlock", 2, "magical-cunning", None ] do
    let world = worldOf key level
    let action = act "cass" $"Cass uses {feature} on {target}" (UseFeature(FeatureId feature, target |> Option.map CharacterId))
    let done' = Mechanics.run (Rng.seeded 7UL) world [ action ]
    let fight = Combat.partyAttacks 1UL 3 world [ action ] |> Combat.startingFoes world
    let events = done'.Events |> List.map (fun event -> (sprintf "%A" event).Split('\n')[0])
    let refused = done'.Rolls |> List.tryPick (function Refused(_, why) -> Some("REFUSED " + why) | _ -> None)
    printfn "%-20s %-12A %s %s" feature target (if fight.IsEmpty then "" else "FIGHT") (refused |> Option.defaultValue (String.concat "; " events))
