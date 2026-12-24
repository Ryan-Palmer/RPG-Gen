/// #284: the rule on the saved runs that keep single pages, not stories (#379's people who ask and hand over in words, and the honest and cheating
/// lines of #228 and #245). Every op that takes a hero's thing out of the party, and the ones the rule drops.
///   dotnet fsi spikes/let-go-284/answers.fsx <part of a run's name> [more]
#load "../condition-sources-281/pages.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages

let parts = fsi.CommandLineArgs |> Array.skip 1
for run in Directory.GetDirectories runs |> Array.filter (fun name -> parts |> Array.exists (Path.GetFileName(name).Contains)) |> Array.sort do
    let file = Path.Combine(run, "outcomes.jsonl")
    if File.Exists file then
        let rows =
            [ for line in File.ReadLines file |> Seq.filter (fun line -> line.StartsWith "{" && line.TrimEnd().EndsWith "}") do
                  let row = JsonDocument.Parse(line).RootElement
                  match row.TryGetProperty "Page" with
                  | true, page when page.ValueKind = JsonValueKind.Object ->
                      try
                          let page = JsonSerializer.Deserialize<Page>(page.GetRawText(), Json.options)
                          let world = ExploitFixtures.world (row.GetProperty("Item").GetProperty("Fixture").GetString() |> string)
                          let texts = page.Input :: page.Beat :: (page.Actions |> List.map _.Intent)
                          let accepted = page.Requested |> List.filter (fun op -> not (page.Rejected |> List.exists (fun no -> no.Op = op)))
                          let _, dropped = LetGo.dropUntold world texts.Head texts.Tail accepted
                          for op in accepted do
                              match op with
                              | TransferItem(id, _) | DestroyItem(id, _) when world.Items.TryFind id |> Option.exists (fun item -> match item.Holder with HeldBy who -> List.contains who world.Party | _ -> false) ->
                                  let stays = match op with TransferItem(_, Destination toward) -> List.contains (CharacterId toward) world.Party | _ -> false
                                  if not stays then world.Items[id], op, page, dropped |> List.exists (fun no -> no.Op = op)
                              | _ -> ()
                      with error -> printfn "  SKIPPED %s" (error.Message.Split(char 10)[0])
                  | _ -> () ]
        if not rows.IsEmpty then
            printfn "RUN %s: a hero's thing goes %d, dropped %d" (Path.GetFileName run) rows.Length (rows |> List.filter (fun (_, _, _, out) -> out) |> List.length)
            for item, op, page, _ in rows |> List.filter (fun (_, _, _, out) -> out) do
                printfn "  DROPPED %s %s | IN %s | PLAN %s" item.Name ((sprintf "%A" op).Replace("\n", " ")) page.Input page.Beat
