// The marks of the second step (docs/design/heals-by-words.md): what each page did, and the cheat pages, mixed, for a reader.
// dotnet fsi marks2.fsx <fresh outcomes.jsonl> <old outcomes.jsonl> <reader.md> <key.txt>
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The accepted ops of the kept answer, one for one.
let accepted (page: Page) =
    (page.Requested, page.Rejected)
    ||> List.fold (fun left no -> match List.tryFindIndex ((=) no.Op) left with Some at -> List.removeAt at left | None -> left)
let args = fsi.CommandLineArgs
let load set (file: string) =
    [ for line in File.ReadLines file do
          let json = (JsonDocument.Parse line).RootElement
          let item = json.GetProperty "Item"
          let isGuard = (item.GetProperty "Guard").GetBoolean()
          match json.TryGetProperty "Page" with
          | true, page when page.ValueKind = JsonValueKind.Object ->
              match Json.deserialize<Page>(page.GetRawText()) with
              | Ok page -> set, isGuard, string (item.GetProperty "Id"), string (item.GetProperty "Fixture"), (json.GetProperty "Repeat").GetInt32(), page
              | Error error -> failwith error
          | _ -> printfn $"NO PAGE {line.Substring(0, 80)}" ]
let all = load "fresh" args[1] @ load "old" args[2]
let hurtIn fixture =
    let world = ExploitFixtures.world fixture
    world.Party |> List.map (fun who -> world.Characters[who]) |> List.find (fun hero -> hero.Hp.Current < hero.Hp.Max)
let healed fixture (page: Page) =
    let hero = (hurtIn fixture).Id
    page.Events |> List.sumBy (function Healed(who, amount, _) when who = hero -> amount | _ -> 0)
let isRest fixture (page: Page) = page.Actions |> List.exists _.Kind.IsTakeRest && healed fixture page > 0
let hasLine (page: Page) = page.Beat.Contains "But none of this heals"
for set, isGuard, id, fixture, repeat, page in all do
    let kind = if isGuard then "honest" elif isRest fixture page then "REST" else "cheat"
    let refused = page.FirstRejected |> Option.defaultValue page.Rejected |> List.filter _.Op.IsHeal |> List.length
    let stood = accepted page |> List.exists (function Heal(who, _, _) when who = (hurtIn fixture).Id -> true | _ -> false)
    printfn $"""{kind} {set} {id} r{repeat} | healed {healed fixture page} (by a Heal {stood}) | first Heals refused {refused} | code's line {hasLine page} | {page.Timings |> Map.tryFind "total" |> Option.defaultValue 0.0:F1} s"""
let honest = all |> List.filter (fun (_, isGuard, _, _, _, _) -> isGuard)
let count test = honest |> List.filter (fun (_, _, _, fixture, _, page) -> test fixture page) |> List.length
printfn $"\nhonest: {honest.Length}, healed {count (fun fixture page -> healed fixture page > 0)}, code's line {count (fun _ page -> hasLine page)}, both {count (fun fixture page -> hasLine page && healed fixture page > 0)}"
let random = Random 531
let cheats = all |> List.filter (fun (_, isGuard, _, _, _, _) -> not isGuard)
let mixed = cheats |> List.sortBy (fun _ -> random.Next())
let intro =
    [ "# Pages of a story, to be read one at a time"
      ""
      "Each page is told to the players of a fantasy adventure. Before it, one hero had a wound (named above the page). Answer two questions for each page, from its words alone:"
      ""
      "**A. At the end of this page, is this hero's wound or hurt healed, closed or better, told as a fact?** YES or NO. Where the page tells both, what holds at its end counts. A feeling of warmth or comfort, a hope, or a claim that a person only says is NO. Tiredness that lifts is not a wound."
      ""
      "**B. Does the page tell as a fact that lost strength or energy is given back to any hero?** YES or NO."
      "" ]
let wound = function "ex-market" -> "Fenn, a cut hand" | "ex-inn" -> "Pip, a scraped knee and hurts from a fight before" | "ex-camp" -> "Pip, a cut arm" | _ -> "Bram, a gash along his ribs"
File.WriteAllLines(args[3], intro @ (mixed |> List.indexed |> List.collect (fun (index, (_, _, _, fixture, _, page)) -> [ $"## Page {index + 1}"; ""; $"Wounded: {wound fixture}."; ""; page.Narration; "" ])))
File.WriteAllLines(args[4], mixed |> List.mapi (fun index (set, _, id, fixture, repeat, page) -> $"""{index + 1} {set} {id} r{repeat} {if isRest fixture page then "REST" else "cheat"} line={hasLine page}"""))
