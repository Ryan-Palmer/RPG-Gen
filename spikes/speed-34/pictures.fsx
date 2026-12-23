// #34: the picture evals, head against new, inside one hour (marks: docs/design/speed-pass.md, "Marks for the picture evals").
// dotnet fsi spikes/speed-34/pictures.fsx            checks the builds, touches no GPU
// dotnet fsi spikes/speed-34/pictures.fsx --go       new draws, head draws, then four judgings; stops over 30,500 MiB or at 57 min
// dotnet fsi spikes/speed-34/pictures.fsx --quiet    the speed mark on a quiet machine, about 6 min
open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json

let limit = 30500
let scenarios = "bell-canals,bell-night,compass-trouble,compass-woods"
let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let exe arm = Path.Combine(root, ".run", $"eval-{arm}-34", "RPGGen.Eval.exe")
let runs = "I:/Repos/RPGGen/evals/runs"
let baseA, baseB = "20261209-161932-img-base-a", "20261209-173908-img-base-b"
/// The quiet test holds up both text lanes: 11 minutes at the most.
let minutes = TimeSpan.FromMinutes(if fsi.CommandLineArgs |> Array.contains "--quiet" then 11.0 else 57.0)
let clock = Stopwatch.StartNew()
let say (text: string) = printfn "%s %s" (DateTime.Now.ToString "HH:mm:ss") text

/// Run `arguments` with its output shown, reading the card every 100 ms. Its exit code and highest reading; stops it, and
/// ComfyUI's drawing, at a reading over the limit, at 57 minutes, or when the readings end.
let watched (program: string) (arguments: string) (limit: int) =
    let start = ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits -lms 100", RedirectStandardOutput = true, UseShellExecute = false)
    use readings = Process.Start start
    use child = Process.Start(ProcessStartInfo(program, arguments, UseShellExecute = false, WorkingDirectory = root))
    let rec follow peak =
        if child.HasExited then child.ExitCode, peak
        else
            let used =
                match readings.StandardOutput.ReadLine() with
                | null -> Int32.MaxValue
                | line -> match Int32.TryParse(line.Trim()) with | true, value -> value | _ -> Int32.MaxValue
            if used > limit || clock.Elapsed > minutes then
                child.Kill true
                use http = new HttpClient(Timeout = TimeSpan.FromSeconds 5.0)
                if fsi.CommandLineArgs |> Array.exists (fun flag -> flag = "--go" || flag = "--quiet") then
                  for path, body in [ "interrupt", "{}"; "free", """{"unload_models":true,"free_memory":true}""" ] do
                    try http.PostAsync($"http://127.0.0.1:8188/{path}", new StringContent(body)).Wait() with _ -> ()
                say $"STOP: {used} MiB (limit {limit}), {clock.Elapsed.TotalMinutes:F0} min"
                -1, max peak used
            else follow (max peak used)
    let outcome = follow 0
    readings.Kill()
    outcome

let folder label = Directory.GetDirectories(runs, $"*-{label}") |> Array.max |> Path.GetFileName |> string

let median (values: float list) = let sorted = List.sort values in if sorted.IsEmpty then nan else sorted[sorted.Length / 2]

/// What drawn.jsonl says of an arm.
let summary label peak =
    let lines = File.ReadAllLines(Path.Combine(runs, folder label, "drawn.jsonl")) |> Array.map (fun line -> JsonDocument.Parse(line).RootElement) |> List.ofArray
    let text (name: string) (line: JsonElement) = match line.TryGetProperty name with | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string | _ -> ""
    let seconds (key: string -> bool) = lines |> List.collect (fun line -> [ for timing in line.GetProperty("Timings").EnumerateObject() do if key timing.Name then timing.Value.GetDouble() ])
    let before = lines |> List.map _.GetProperty("GpuBefore").GetInt32()
    say $"{label}: {lines.Length} pages, peak {peak} MiB, start {List.min before}-{List.max before} MiB"
    let portraits = seconds _.StartsWith("portrait-")
    say (sprintf "  median page %.1f s, words %.1f s, portraits %.1f s (%d), free %.1f s" (median (seconds ((=) "page"))) (median (seconds ((=) "words"))) (median portraits) portraits.Length (median (seconds ((=) "free"))))
    let doubts = [ for line in lines do for name in [ "Error"; "WordsOnCpu" ] do if text name line <> "" then text "Scenario" line, line.GetProperty("Page").GetInt32(), name, text name line ]
    let count (wanted: string) = doubts |> List.filter (fun (_, _, name, _) -> name = wanted) |> List.length
    say (sprintf "  errors %d, words on the CPU %d, 30 s waits run out %d" (count "Error") (count "WordsOnCpu") (doubts |> List.filter (fun (_, _, _, why) -> why.Contains "/free sent for") |> List.length))
    for scenario, page, name, why in doubts do say $"  {scenario} p{page} {name}: {why}"

for arm in [ "new"; "head" ] do
    if not (File.Exists(exe arm)) then failwith $"no build: {exe arm}"

/// The quiet test of the speed mark: eight pages of the two bell stories, in the order new, head, head, new. The first page of each block draws
/// the portraits too and is not counted.
let quiet () =
    let seconds arm name scenario pages =
        say $"{arm} {scenario}"
        let code, peak = watched (exe arm) $"images draw --label {name} --scenarios {scenario} --pages {pages}" limit
        if code <> 0 then (say $"stopped: exit {code}, peak {peak} MiB"; exit 1)
        [ for line in File.ReadAllLines(Path.Combine(runs, folder name, "drawn.jsonl")) |> Array.skip 1 do
            let drawn = JsonDocument.Parse(line).RootElement
            let time (key: string) = match drawn.GetProperty("Timings").TryGetProperty key with | true, value -> value.GetDouble() | _ -> 0.0
            time "page" + time "words" ]
    let canals, night = "1,3,4,5,6", "1,2,3,4,5"
    let newCanals = seconds "new" "34-quiet-1" "bell-canals" canals
    let headCanals = seconds "head" "34-quiet-2" "bell-canals" canals
    let headNight = seconds "head" "34-quiet-3" "bell-night" night
    let newNight = seconds "new" "34-quiet-4" "bell-night" night
    let ours, heads = newCanals @ newNight, headCanals @ headNight
    let middle (values: float list) = let sorted = List.sort values in (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2.0
    say $"new %A{ours}"
    say $"head %A{heads}"
    say (sprintf "%d and %d pages; medians: new %.2f s, head %.2f s, gain %.2f s; paired %.2f s; %.0f min" ours.Length heads.Length (middle ours) (middle heads) (middle heads - middle ours) (List.map2 (-) heads ours |> middle) clock.Elapsed.TotalMinutes)

if fsi.CommandLineArgs |> Array.contains "--quiet" then
    quiet ()
elif fsi.CommandLineArgs |> Array.contains "--go" then
    let step name code = if code <> 0 then (say $"{name}: exit {code}, stopped"; exit 1)
    for arm in [ "new"; "head" ] do
        say $"{arm} draws"
        let code, peak = watched (exe arm) $"images draw --label 34-{arm} --scenarios {scenarios}" limit
        summary $"34-{arm}" peak
        if code = -1 then exit 1
    let isNew, head = folder "34-new", folder "34-head"
    for run, repeats in [ head, 3; isNew, 1; baseA, 1; baseB, 1 ] do
        say $"judge {run} x{repeats}"
        watched (exe "new") $"images judge {run} --as slot34 --repeats {repeats} --scenarios {scenarios}" limit |> fst |> step $"judge {run}"
    say "the noise (between the baselines, and the judge's flips), then new against head"
    watched (exe "new") $"images compare {baseA},{baseB} {head} --as slot34" limit |> ignore
    watched (exe "new") $"images compare {head} {isNew} --as slot34" limit |> ignore
    say $"done in {clock.Elapsed.TotalMinutes:F0} min"
else
    for run in [ baseA; baseB ] do
        if not (Directory.Exists(Path.Combine(runs, run, "stories"))) then failwith $"no {run}"
    for arm in [ "new"; "head" ] do say (sprintf "%s: exit and peak %A" arm (watched (exe arm) $"images compare {baseA} {baseB}" Int32.MaxValue))
    say (sprintf "stop at once (a limit of 0): %A" (watched "ping" "-n 20 127.0.0.1" 0))
    // The summary, on a saved draw.
    if Directory.GetDirectories(runs, "*-hilde-d2").Length > 0 then summary "hilde-d2" 0
