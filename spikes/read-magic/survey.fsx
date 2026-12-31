// Every spell a hero of level 1 to 5 can have, cast outside a fight on each kind of target. No model.
//   dotnet build src/RPGGen.Eval, then: dotnet fsi spikes/read-magic/survey.fsx
#load "world.fsx"
open RPGGen.Core
open World

let kinds = [ "bard"; "cleric"; "druid"; "paladin"; "ranger"; "sorcerer"; "warlock"; "wizard" ]
let known = kinds |> List.collect (fun key -> [ 1 .. 5 ] |> List.collect (fun level -> (worldOf key level).Characters[cass].Spells |> Option.defaultValue Set.empty |> Set.toList |> List.map (fun spell -> spell, (key, level)))) |> List.groupBy fst |> List.map (fun (spell, by) -> spell, by |> List.map snd |> List.head, by |> List.map (snd >> fst) |> List.distinct)
printfn "%d spells" known.Length
for key, (kind, level), all in known |> List.sortBy (fun (key, _, _) -> (Spells.tryFind key).Value.Level, key) do
    let spell = (Spells.tryFind key).Value
    let world = worldOf kind level
    let calm = without "wolf" world
    printfn "\n## %s L%d %A %A %A conc=%b | %s from %d" key spell.Level spell.CastingTime spell.Range spell.Duration spell.Concentration (String.concat "," all) level
    for name, world, targets in
        [ "nobody ", calm, []
          "self   ", calm, [ "cass" ]
          "friend ", calm, [ "bram" ]
          "guard  ", calm, [ "guard" ]
          "nan    ", calm, [ "nan" ]
          "wolf   ", world, [ "wolf" ] ] do
        printfn "  %s %s" name (show world (targets |> List.map CharacterId) spell)
