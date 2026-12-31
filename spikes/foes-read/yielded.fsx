// A band that has yielded, and a hero strikes one of them: who fights? No model.
#r "../../.run/eval-foes/RPGGen.Core.dll"
#r "../../.run/eval-foes/RPGGen.Engine.dll"
#r "../../.run/eval-foes/FSharp.SystemTextJson.dll"
#r "../../.run/eval-foes/FsToolkit.ErrorHandling.dll"
open RPGGen.Core
open RPGGen.Engine

let spec = { Samples.compass with Party = Samples.compass.Party @ Samples.drownedBell.Party }
let begun = Evolve.fold Evolve.empty (Setup.opening spec |> Result.defaultWith (failwithf "%A"))
let toll =
    CreateCharacter
        { Name = "The Toll-Takers"; Pronouns = None; Concept = "a gang"; Visual = "rough men in leather"; Description = ""
          StatBlock = Some "bandit"; Attitude = Hostile; Place = Place "here"; Carrying = [] }
let _, made, _ = Decide.applyOps (Decide.unchecked (Rng.seeded 7UL)) begun [ toll ]
let met = Evolve.fold begun made
let leader = CharacterId "the-toll-takers"
let band = Bands.gather None 7UL 1 [] "" met [ leader ]
let several = Evolve.fold met band
let members = World.bandMembers several.Bands.Head
let gaveUp = Evolve.fold several (members |> List.map (fun id -> AttitudeChanged(id, Indifferent)))
let blow: PlannedAction = { Actor = CharacterId "bram"; Intent = "Bram strikes the Toll-Taker Leader"; Kind = Attack(leader, None) }
printfn "yielded, struck: in the fight %A of %A" (Combat.partyAttacks 7UL 2 gaveUp [ blow ] |> Combat.startingFoes gaveUp) members
printfn "asked whom: %A" (WhomBlow.missed gaveUp [ blow ] [ { blow with Intent = "Bram strikes the nearest raider" } ])
printfn "asked whom, named: %A" (WhomBlow.missed gaveUp [ blow ] [ blow ])
// They ran next door, and the page shows them back.
printfn "name taken: %A %A" (WhomBlow.nameFrom gaveUp "The toll-takers are back" "" "The Toll-Takers") (WhomBlow.nameFrom gaveUp "The toll-takers are back" "" "Tall Toll-Taker")
