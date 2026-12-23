// #34: the picture evals, head against new, inside one hour (marks: docs/design/speed-pass.md, "Marks for the picture evals").
// dotnet fsi spikes/speed-34/pictures.fsx            checks the builds, touches no GPU
// dotnet fsi spikes/speed-34/pictures.fsx --go       new draws, head draws, then four judgings; stops over 30,500 MiB or at 60 min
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
let clock = Stopwatch.StartNew()
let say (text: string) = printfn "%s %s" (DateTime.Now.ToString "HH:mm:ss") text

/// Run `arguments` with its output shown, reading the card every 100 ms. Its exit code and highest reading; stops it, and
/// ComfyUI's drawing, at a reading over the limit, at 60 minutes, or when the readings end.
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
            if used > limit || clock.Elapsed > TimeSpan.FromMinutes 60.0 then
                child.Kill true
                use http = new HttpClient(Timeout = TimeSpan.FromSeconds 5.0)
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
    say $"  median page {median (seconds ((=) "page")):F1} s, words {median (seconds ((=) "words")):F1} s, portraits {median (seconds _.StartsWith("portrait-")):F1} s ({(seconds _.StartsWith("portrait-")).Length}), free {median (seconds ((=) "free")):F1} s"
    say $"  errors {lines |> List.filter (text "Error" >> (<>) "") |> List.length}, words on the CPU {lines |> List.filter (text "WordsOnCpu" >> (<>) "") |> List.length}, 30 s waits run out {lines |> List.sumBy (fun line -> [ "Error"; "WordsOnCpu" ] |> List.filter (fun name -> (text name line).Contains "/free sent for") |> List.length)}"
    for line in lines do
        for name in [ "Error"; "WordsOnCpu" ] do
            if text name line <> "" then say $"  {text "Scenario" line} p{line.GetProperty("Page").GetInt32()} {name}: {text name line}"

for arm in [ "new"; "head" ] do
    if not (File.Exists(exe arm)) then failwith $"no build: {exe arm}"

if fsi.CommandLineArgs |> Array.contains "--go" then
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
    for arm in [ "new"; "head" ] do say $"{arm}: exit and peak {watched (exe arm) $"images compare {baseA} {baseB}" Int32.MaxValue}"
    say $"stop at once (a limit of 0): {watched "ping" "-n 20 127.0.0.1" 0}"
