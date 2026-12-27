// The page lists of the field's tuning and gate (#552, walk-stays.md section 9). A page is (run, story, number); the runs are only on
// this PC. No line is in both, and none of the gate's is in an older set of #552. Prints counts only. No model.
//   dotnet fsi spikes/walk-stays-552/ends-sets.fsx
#load "pages.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open Pages
let read (file: string) = [ for item in JsonDocument.Parse(File.ReadAllText $"evals/arrivals/{file}.json").RootElement.EnumerateArray() -> item ]
let text (name: string) (item: JsonElement) = item.GetProperty(name).GetString() |> string
let old = read "tune" @ read "gate"
let oldLines = old |> List.map (text "Input") |> Set.ofList
/// Pages where a reader had the whole party there: the tuning needs some arrivals.
let there =
    [ for file, set in [ "tune-a", "tune"; "gate-a", "gate" ] do
          let yes = File.ReadAllLines $"evals/arrivals/{file}.tsv" |> Seq.map _.Split('\t') |> Seq.filter (fun parts -> parts.Length > 1 && parts[1].Trim().ToLowerInvariant().StartsWith "yes") |> Seq.map (Array.head) |> Set.ofSeq
          for item in read set do if yes.Contains(text "Id" item) then text "Page" item ]
    |> Set.ofList
let key (turn: Saved.Turn) = $"{turn.Run} {turn.Story} {turn.Page.Number}"
let order (turn: Saved.Turn) = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key turn + "552-ends")))
let good = turns |> List.filter (fun turn -> replays turn.Before turn.Page)
let offered (turn: Saved.Turn) = not (PartyMove.endings turn.Earlier (Mechanics.run (Rng.fixedRolls (d20s turn.Page)) turn.Before turn.Page.Actions).World turn.Page.Rolls).IsEmpty
/// One page a line.
let pick count (wanted: Saved.Turn -> bool) (from: Saved.Turn list) =
    from |> List.filter wanted |> List.sortBy order |> List.distinctBy _.Page.Input |> Seq.filter offered |> Seq.truncate count |> List.ofSeq
let isNear turn = not (near turn).IsEmpty
let seen, fresh = good |> List.partition (fun turn -> oldLines.Contains turn.Page.Input)
let nearLines = fresh |> List.filter isNear |> List.map _.Page.Input |> Set.ofList
let tuneThere = seen |> pick 25 (fun turn -> there.Contains(key turn))
let tuneNear = seen |> pick 20 (fun turn -> isNear turn && not (moved turn) && not (tuneThere |> List.exists (fun other -> other.Page.Input = turn.Page.Input)))
let gateNear = fresh |> pick 110 (fun turn -> isNear turn && not (moved turn))
let taken = gateNear |> List.map _.Page.Input |> Set.ofList
let gateMoved = fresh |> pick 30 (fun turn -> isNear turn && moved turn && not (taken.Contains turn.Page.Input))
let gatePlain = fresh |> pick 40 (fun turn -> not (nearLines.Contains turn.Page.Input) && not (moved turn))
/// A list once made is frozen: later runs would change the draw.
let write (file: string) (groups: (string * Saved.Turn list) list) =
  if File.Exists $"evals/arrivals/{file}.json" then printfn "%s: there already, left as it is" file else
    let items = [ for kind, found in groups do for turn in found -> {| Kind = kind; Run = turn.Run; Story = turn.Story; Number = turn.Page.Number |} ]
    let items = items |> List.mapi (fun index item -> {| item with Id = $"{file[0]}{index + 1}" |})
    File.WriteAllText($"evals/arrivals/{file}.json", "[\n" + (items |> List.map (fun item -> "  " + JsonSerializer.Serialize item) |> String.concat ",\n") + "\n]\n")
    printfn "%s: %A" file (items |> List.countBy _.Kind)
let tuned = tuneThere @ tuneNear |> List.map _.Page.Input |> Set.ofList
let tuneMore = seen |> pick 45 (fun turn -> isNear turn && not (moved turn) && not (tuned.Contains turn.Page.Input))
write "ends-tune-2" [ "near", tuneMore ]
write "ends-tune" [ "there", tuneThere; "near", tuneNear ]
write "ends-gate" [ "near", gateNear; "moved", gateMoved; "plain", gatePlain ]
