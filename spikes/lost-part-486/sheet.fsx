// The readers' sheet of a run: dotnet fsi sheet.fsx b|c <label> [wrong.json]. Shuffled by hash; the key goes beside it. It holds secrets: never committed.
// wrong.json: a list of { Case, Fault, By, What, Lead }: a case of the set with words that are wrong on purpose.
#load "cases.fsx"
open System
open System.IO
open System.Security.Cryptography
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open Cases

type Wrong = { Case: string; Fault: string; By: string; What: string; Lead: string }
let args = fsi.CommandLineArgs
let folder = Path.Combine(__SOURCE_DIRECTORY__, "../../.run/lost-part", args[2])
let cases = if args[1] = "b" then saved () else planted ()
let hash (text: string) = SHA256.HashData(Text.Encoding.UTF8.GetBytes text) |> Convert.ToHexString

let secrets (world: World) (beat: Beat) =
    let arc = world.Arc.Value
    let act = StoryArc.current arc |> Option.get
    [ yield $"- The story: {arc.Throughline}"
      yield $"- Its ending question: {arc.Ending}"
      yield $"- The danger in this act: {act.Front.Name}, wanting {act.Front.Wants}"
      for step in act.Front.Steps do yield $"  - it will: {step}"
      for entry in arc.Cast do
          if entry.Kind <> CastPlace then
              let wants = entry.Wants |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""
              yield $"- {entry.Name}: {entry.Role}.{wants}"
      for other in arc.Beats do
          if other.Key <> beat.Key && other.Reached.IsNone && other.Act = act.Number then yield $"- Another event: {other.What} ({other.Lead})"
      for secret in world.Notebook.Secrets do if not (Notebook.earned secret) then yield $"- A secret: {secret.Truth}" ]

let item (case: Case) (by: string) (what: string) (lead: string) =
    let world = Evolve.ofPages case.Pages
    let beat, _, gone = (LostPart.wanted case.Pages).Value
    String.concat "\n"
        [ yield "THE LAST PAGES:"
          for page in case.Pages |> List.rev |> List.truncate 3 |> List.rev do yield page.Narration; yield ""
          yield $"GONE: {gone.Name}"
          yield $"THE EVENT AS PLANNED: {beat.What}"
          yield $"  What it was to tell: {beat.Lead}"
          yield $"THE NEW EVENT, shown by {by}: {what}"
          yield $"  What points to it: {lead}"
          yield "WHAT ONLY THE DUNGEON MASTER KNOWS:"
          yield! secrets world beat ]

let kept =
    [ for case in cases do
          use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, $"{case.Id}.json")))
          let events = JsonSerializer.Deserialize<Event list>(doc.RootElement.GetProperty("Events").GetRawText(), Json.options)
          match events with
          | [ PartMoved(_, _, _, Some beat, cast) ] ->
              let arc = (Evolve.ofPages case.Pages).Arc.Value
              let names = beat.Needs |> List.choose (fun key -> arc.Cast @ cast |> List.tryFind (fun entry -> entry.Key = key)) |> List.map _.Name
              let by = match names with [ place ] -> $"what is there to see at {place}, with nobody" | [ who; place ] -> $"{who}, at {place}" | other -> String.Join(", ", other)
              case.Id, "", item case by beat.What beat.Lead
          | _ -> () ]
let wrong =
    if args.Length < 4 then []
    else
        JsonSerializer.Deserialize<Wrong list>(File.ReadAllText args[3], Json.options)
        |> List.mapi (fun index one -> $"w{index + 1}", one.Fault, item (cases |> List.find (fun case -> case.Id = one.Case)) one.By one.What one.Lead)
let mixed = kept @ wrong |> List.sortBy (fun (id, _, _) -> hash $"sheet {args[2]} {id}")
File.WriteAllText(Path.Combine(folder, "sheet.md"), mixed |> List.mapi (fun index (_, _, text) -> $"# Item {index + 1}\n\n{text}\n") |> String.concat "\n")
File.WriteAllLines(Path.Combine(folder, "key.tsv"), mixed |> List.mapi (fun index (id, fault, _) -> $"{index + 1}\t{id}\t{fault}"))
printfn "%d items: %d kept, %d wrong on purpose" mixed.Length kept.Length wrong.Length
