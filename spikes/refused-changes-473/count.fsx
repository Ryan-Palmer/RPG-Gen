// #473, the count.  dotnet fsi spikes/refused-changes-473/count.fsx <runs folder> <first day> <out.txt>
// The out file holds bots' lines: never commit it.
#load "saved.fsx"
open System.IO
open RPGGen.Core
open Saved

let pages = all fsi.CommandLineArgs[1] |> List.filter (fun saved -> System.String.CompareOrdinal(saved.Run, fsi.CommandLineArgs[2]) >= 0)
let withRefused = pages |> List.choose (fun saved -> match refusedHeroes saved with [] -> None | heroes -> Some(saved, heroes))
printfn $"{pages.Length} answers out of a fight; {withRefused.Length} with a hero whose every act was refused; pages this build cannot read {unread.Count}"

let found =
    [ for saved, heroes in withRefused do
          for who in heroes do
              for op in accepted saved.Page do
                  for kind in harms saved who op do saved, who, op, kind ]

let different some = some |> List.distinctBy (fun (saved: Saved, who, op, kind) -> saved.Page.Input, who, op, kind) |> List.length
for kind, some in found |> List.groupBy (fun (_, _, _, kind) -> kind) do
    let answers = some |> List.distinctBy (fun (saved, _, _, _) -> saved.Run, saved.Key) |> List.length
    printfn $"{kind}: {answers} answers, {different some} different"
printfn $"any: {found |> List.distinctBy (fun (saved, _, _, _) -> saved.Run, saved.Key) |> List.length} answers"

File.WriteAllLines(fsi.CommandLineArgs[3],
    found |> List.groupBy (fun (saved, who, _, _) -> saved.Page.Input, who) |> List.mapi (fun index ((input, who), some) ->
        let saved, _, _, _ = some.Head
        let ops = some |> List.map (fun (_, _, op, kind) -> sprintf "%s %s" kind (RPGGen.Engine.Json.serialize op)) |> List.countBy id |> List.map (fun (op, count) -> $"      {count}x {op}") |> String.concat "\n"
        let acts = saved.Page.Actions |> List.map (fun action -> sprintf "%s: %s" (Id.character action.Actor) action.Intent) |> String.concat " ## "
        let reasons = saved.Page.Rolls |> List.choose (function Refused(who, why) -> Some $"{Id.character who}: {why}" | _ -> None) |> String.concat " ## "
        $"[{index + 1}] {saved.Run} {saved.Key} hero {Id.character who}, pages {some |> List.distinctBy (fun (saved, _, _, _) -> saved.Run, saved.Key) |> List.length}\n   IN {input}\n   ACTS {acts}\n   REFUSED {reasons}\n{ops}\n   BEAT {saved.Page.Beat}"))
