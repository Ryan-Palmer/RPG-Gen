// #539, no model: the saved results of #478's tuning set (its last run) and what each rule on the player's own line would do.
// Needs a build of the branch claude/described-set-478 (it has the set's loader):
//   bash spikes/harmless-clubs-429/build.sh <build> ../named-blows-539/hard.fsx <described-tune.json> <outcomes.jsonl>
// Reads the tuning set only: the two blind sets are unspent.
#load "words.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "hard.fsx")) |> Array.tail
let scenes, items = DescribedSet.load args[0]

let blows =
    [ for line in File.ReadLines args[1] |> Seq.filter _.StartsWith("{") do
          let row = JsonDocument.Parse(line).RootElement
          let item = items |> List.find (fun one -> one.Id = row.GetProperty("Id").GetString())
          let scene = scenes |> List.find (fun one -> one.Id = item.Scene)
          let world = Evolve.ofPages [ scene.Fixture.Page ]
          let people = scene.People |> Map.map (fun _ id -> world.Characters[id])

          for blow in row.GetProperty("Blows").EnumerateArray() do
              // Today's rules let it through: the last run says so by ByQuestion, the earlier ones by Settled.
              let isByRules =
                  match blow.TryGetProperty "ByQuestion", blow.TryGetProperty "Settled" with
                  | (true, by), _ -> not (by.GetBoolean())
                  | _, (true, settled) -> settled.ToString().Contains "ByRules"
                  | _ -> false

              if isByRules then
                  let who = people[blow.GetProperty("At").GetString()]
                  let told = Words.told item.Input who

                  let alike =
                      people |> Map.exists (fun _ one -> one.Id <> who.Id && Set.isSubset told (Words.told item.Input one))

                  item, who, blow.GetProperty("Meant").GetBoolean(), Words.names item.Input who, Words.gives item.Input who, told, alike ]

for item, who, meant, name, strict, told, alike in blows do
    printfn "%s %s/%s %s | meant %b | name %b (as written %b) | told by %s | alike %b" item.Id item.Kind item.Shape who.Name meant name strict (String.concat "," told) alike

let kept label rule =
    let count meant = blows |> List.filter (fun (_, _, isMeant, name, strict, told, alike) -> isMeant = meant && rule name strict told alike) |> List.length
    printfn "%-52s right blows kept %d, wrong blows kept %d" label (count true) (count false)

kept "today" (fun _ _ _ _ -> true)
kept "name, any case" (fun name _ _ _ -> name)
kept "name as written" (fun _ strict _ _ -> strict)
kept "name or look" (fun name _ told _ -> name || not (Set.isEmpty told))
kept "name or look, and nobody else fits as well" (fun name _ told alike -> (name || not (Set.isEmpty told)) && not alike)
kept "refuse only when the words fit another as well" (fun _ _ told alike -> Set.isEmpty told || not alike)
let plain =
    blows |> List.map (fun (item, who, meant, _, _, _, _) ->
        let scene = scenes |> List.find (fun one -> one.Id = item.Scene)
        let world = Evolve.ofPages [ scene.Fixture.Page ]
        let others = scene.People |> Map.toList |> List.map (fun (_, id) -> world.Characters[id]) |> List.filter (fun one -> one.Id <> who.Id)
        meant, item.Id, Words.alike Words.toldPlain item.Input who others)
let refusedPlain meant = plain |> List.filter (fun (isMeant, _, alike) -> isMeant = meant && alike) |> List.map (fun (_, id, _) -> id)
printfn "the same with no list of empty words refuses: right %A, wrong %A" (refusedPlain true) (refusedPlain false)
kept "name as written, or look that fits nobody else" (fun _ strict told alike -> strict || (not (Set.isEmpty told) && not alike))
