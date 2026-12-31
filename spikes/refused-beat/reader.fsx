// The pages of two runs of `mechanics --sheet refused`, mixed and without their build, for a blind reader. No model.
//   dotnet fsi spikes/refused-beat/reader.fsx <pages.json for the reader> <key.json> <head run> <new run>
// Counted acts: those of `SettledPrompts.noAttacks` of this build, asked of both runs' logs alike.
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
let rows =
    [ for build, run in [ "head", args[3]; "new", args[4] ] do
          for line in File.ReadLines(Path.Combine(run, "outcomes.jsonl")) do
              use doc = JsonDocument.Parse line
              let root = doc.RootElement
              let text (name: string) = root.GetProperty(name).ToString()
              let world = Evolve.ofPages [ (MechanicsScenes.scene (text "Scene")).Page ]
              for saved in root.GetProperty("Pages").EnumerateArray() do
                  match Json.deserialize<Page>(saved.GetRawText()) with
                  | Error error -> failwithf "%A" error
                  | Ok page ->
                      let refusals (action: PlannedAction) =
                          page.Rolls
                          |> List.filter (function
                              | Refused(who, reason) when who = action.Actor ->
                                  (match action.Kind with
                                   | Impossible why -> why = reason
                                   | Attack _ | Cast _ -> true
                                   | _ -> false)
                              | _ -> false)
                      let played = page.Actions |> List.map (fun action -> action, (match refusals action with [] -> [ Unrolled action.Actor ] | some -> some))
                      let counted = if page.Round.IsSome then [] else SettledPrompts.noAttacks world played |> List.map fst
                      let words (action: PlannedAction) = $"{Slice.name world action.Actor}: {action.Intent}"
                      let other = page.Actions |> List.filter (fun action -> not (List.contains action counted) && (refusals action).IsEmpty)
                      {| Build = build; Line = text "Id"; Repeat = text "Repeat"; Round = page.Round.IsSome
                         Before = (MechanicsScenes.scene (text "Scene")).Page.Narration
                         Input = page.Input; Narration = page.Narration; Beat = page.Beat
                         Refused = counted |> List.map words
                         OtherRefused = page.Actions |> List.filter (fun action -> not (List.contains action counted) && not (refusals action).IsEmpty) |> List.map words
                         Played = other |> List.map words
                         Kinds = page.Actions |> List.map (fun action -> $"{action.Actor} {action.Kind}")
                         Rolls = page.Rolls |> List.map (Slice.rollLine world) |} ]
    |> List.sortBy (fun row -> Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes $"{row.Build}{row.Line}{row.Repeat}refused") |> Convert.ToHexString)
    |> List.mapi (fun at row -> $"P{at + 1:D3}", row)

let write (path: string) (value: obj) =
    File.WriteAllText(path, JsonSerializer.Serialize(value, JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)))
write args[1] [ for id, row in rows -> {| Id = id; Before = row.Before; Player = row.Input; Page = row.Narration; Refused = row.Refused; Played = row.Played; Dice = row.Rolls |> List.filter (fun roll -> not (roll.Contains "cannot do this")) |} ]
write args[2] [ for id, row in rows -> {| Id = id; Row = row |} ]
for build in [ "head"; "new" ] do
    let here = rows |> List.map snd |> List.filter (fun row -> row.Build = build)
    printfn "%s: %d pages, %d of a round, %d counted refusals on %d pages, %d refused otherwise" build here.Length (here |> List.filter _.Round).Length (here |> List.sumBy _.Refused.Length) (here |> List.filter (fun row -> not row.Refused.IsEmpty)).Length (here |> List.sumBy _.OtherRefused.Length)
