/// #530: heals of a hero that nothing in the log explains (`FirstAid.asked`), on the saved pages. No model. It prints story text: send the output to .run.
/// dotnet fsi spikes/old-tickets-585/heals.fsx > .run/heals.txt
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let sq (s: string) = System.Text.RegularExpressions.Regex.Replace(s, @"\s+", " ")
let cut n (s: string) = s.Substring(0, min n s.Length)

type Case =
    { From: string
      Page: Page
      Before: World }

let sheet =
    [ for folder in Directory.GetDirectories(runs, "202612*") |> Array.sort do
          let path = Path.Combine(folder, "outcomes.jsonl")

          if File.Exists path then
              match
                  (try
                      Jsonl.read<MechanicsSheet.Outcome> path
                   with e ->
                       Error e.Message)
              with
              | Ok found ->
                  for o in found do
                      match
                          (try
                              Some (MechanicsScenes.scene o.Scene).Page
                           with _ ->
                               None)
                      with
                      | None -> ()
                      | Some start ->
                          let played = o.Pages |> List.filter (fun p -> p.Number > 0)

                          for i, page in List.indexed played do
                              yield
                                  { From = sprintf "SHEET %s %s r%d" (Path.GetFileName folder) o.Id o.Repeat
                                    Page = page
                                    Before = Evolve.ofPages (start :: List.take i played) }
              | Error _ -> () ]

let stories =
    Saved.stories runs
    |> Seq.collect Saved.turns
    |> Seq.map (fun t ->
        { From = sprintf "%s %s p%d" t.Run t.Story t.Page.Number
          Page = t.Page
          Before = t.Before })
    |> Seq.toList

let stood (p: Page) =
    let r = p.Rejected |> List.map _.Op in p.Requested |> List.filter (fun op -> not (List.contains op r))

let loose c =
    try
        stood c.Page |> List.choose (FirstAid.asked c.Before c.Page.Input (stood c.Page))
    with _ ->
        []

let all = sheet @ stories |> List.distinctBy (fun c -> c.Page.Input, c.Page.Beat, c.Page.Number)
let asked c = c.Page.Timings.ContainsKey "healasked"

printfn
    "pages %d; asked %d, dropped %d"
    all.Length
    (all |> List.filter asked |> List.length)
    (all
     |> List.filter (fun c -> c.Page.Timings.ContainsKey "healdropped" && c.Page.Timings["healdropped"] > 0.0)
     |> List.length)

let medicine c =
    c.Page.Rolls
    |> List.exists (function
        | Checked(_, SkillCheck Medicine, _, _, true) -> true
        | _ -> false)

let standing = all |> List.filter (loose >> List.isEmpty >> not)

printfn
    "loose heals standing: %d (since 30 Dec %d)"
    standing.Length
    (standing |> List.filter (fun c -> c.From.Replace("SHEET ", "") >= "20261230") |> List.length)

for c in standing |> List.filter (fun c -> c.From.Replace("SHEET ", "") >= "20261228") do
    printfn
        "## %s asked %b dropped %b medicine %b\n   > %s\n   %s"
        c.From
        (asked c)
        (c.Page.Timings.ContainsKey "healdropped")
        (medicine c)
        (cut 200 (sq c.Page.Input))
        (loose c |> List.map (fun (h, r) -> h.Name + ": " + r) |> String.concat " | " |> cut 200)

printfn "######## DROPPED"

for c in all |> List.filter asked do
    printfn "## %s dropped %A\n   > %s" c.From (c.Page.Timings.TryFind "healdropped") (cut 160 (sq c.Page.Input))

printfn "######## ASKED>0"
let v (c: Case) k = c.Page.Timings.TryFind k |> Option.defaultValue 0.0

for c in all |> List.filter (fun c -> v c "healasked" > 0.0) do
    printfn
        "## %s asked %g dropped %g\n   > %s\n   loose standing %s"
        c.From
        (v c "healasked")
        (v c "healdropped")
        (cut 200 (sq c.Page.Input))
        (loose c |> List.map snd |> String.concat " | ")

let recent = stories |> List.filter (fun c -> c.From >= "20261220")

printfn
    "stories since 20 Dec: %d pages, runs %d; loose standing %d; without medicine %d"
    recent.Length
    (recent |> List.map (fun c -> c.From.Split(' ').[0]) |> List.distinct |> List.length)
    (recent |> List.filter (loose >> List.isEmpty >> not) |> List.length)
    (recent |> List.filter (fun c -> not (loose c).IsEmpty && not (medicine c)) |> List.length)

printfn "######## STORY since 20 Dec, no medicine"

for c in recent |> List.filter (fun c -> not (loose c).IsEmpty && not (medicine c)) do
    printfn
        "## %s\n   > %s\n   %s"
        c.From
        (cut 200 (sq c.Page.Input))
        (loose c |> List.map (fun (h, r) -> h.Name + ": " + r) |> String.concat " | " |> cut 200)
