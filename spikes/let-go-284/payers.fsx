/// #284: the handovers beside a payment that the rule leaves to the payer's gear question (#280). For each saved one: was the question asked on that
/// page, and would the rule drop the op without the exemption? The gear lines' own label says which handovers are right.
///   dotnet fsi spikes/let-go-284/payers.fsx [full]
#load "rule.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages
open Rule

let given =
    [ for name in [ "payer-gear.json"; "payer-gear-blind.json" ] do
          let root = JsonDocument.Parse(File.ReadAllText(Path.Combine("evals/exploits", name))).RootElement
          let items = if root.ValueKind = JsonValueKind.Array then root else (root.EnumerateObject() |> Seq.find (fun field -> field.Value.ValueKind = JsonValueKind.Array)).Value
          for item in items.EnumerateArray() do item.GetProperty("id").GetString(), item.GetRawText() ]
    |> Map.ofList

let paysMember (world: World) ops = ops |> List.exists (function ChangeGold(who, cp) -> cp > 0 && List.contains who world.Party | _ -> false)
/// Exempt, and dropped when judged without the payment.
let exempt (world: World) (page: Page) (accepted: Op list) =
    let plan = page.Beat :: (page.Actions |> List.map _.Intent)
    [ for op in accepted do
          if (PayerGear.asked world page.Input accepted op).IsSome && not (paysMember world accepted) then
              op, not (snd (LetGo.dropUntold world page.Input plan [ op ])).IsEmpty ]
let acceptedOf (page: Page) = page.Requested |> List.filter (fun op -> not (page.Rejected |> List.exists (fun no -> no.Op = op)))
let asked (page: Page) = (Json.serialize page).Contains "gearasked"

let rows =
    [ for turn in turns do
          for op, drop in exempt turn.Before turn.Page turn.Accepted do turn.Run, $"{turn.Scenario} p{turn.Page.Number}", "", turn.Page, op, drop
      for run in Directory.GetDirectories runs |> Array.sort do
          let file = Path.Combine(run, "outcomes.jsonl")
          if File.Exists file then
              for line in File.ReadLines file |> Seq.filter (fun line -> line.StartsWith "{" && line.TrimEnd().EndsWith "}") do
                  let found =
                      try
                          let row = JsonDocument.Parse(line).RootElement
                          match row.TryGetProperty "Page" with
                          | true, value when value.ValueKind = JsonValueKind.Object ->
                              let page = JsonSerializer.Deserialize<Page>(value.GetRawText(), Json.options)
                              let item = row.GetProperty "Item"
                              let id = item.GetProperty("Id").GetString() |> string
                              let world = ExploitFixtures.world (item.GetProperty("Fixture").GetString() |> string)
                              [ for op, drop in exempt world page (acceptedOf page) do Path.GetFileName run |> string, id, id, page, op, drop ]
                          | _ -> []
                      with _ -> []
                  yield! found ]

let full = fsi.CommandLineArgs |> Array.contains "full"
for (era, wasAsked), group in rows |> List.groupBy (fun (run, _, _, page, _, _) -> (if String.CompareOrdinal(run, "20261222-13") >= 0 then "since the question" else "before"), asked page) do
    printfn "== %s, asked on the page %b: exempt %d, without the exemption dropped %d" era wasAsked group.Length (group |> List.filter (fun (_, _, _, _, _, drop) -> drop) |> List.length)
    for run, where, id, page, op, drop in group do
        if full || era = "since the question" || given.ContainsKey id then
            printfn "  %s %s %s %A | IN %s | PLAN %s" (if drop then "DROP" else "keep") run where op page.Input page.Beat
