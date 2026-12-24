/// Where text evals leave the card idle (#366), read from LM Studio's own server logs: every request on the card,
/// whichever run sent it. No model, nothing written. The logs' clock is in whole seconds, so a short call can look like
/// none: read the shares over hours, not minutes.
///   dotnet fsi spikes/eval-lanes-366/idle.fsx [2026-12-23] [from hour] [to hour]
open System
open System.IO
open System.Text.RegularExpressions

type Event =
    | Sent
    | Reading // prompt progress below 100%
    | ReadDone
    | Answered
    | Cut
    | Checked // `lms ps`

let arguments = fsi.CommandLineArgs |> Array.skip 1
let argument index fallback = arguments |> Array.tryItem index |> Option.defaultValue fallback
let day = argument 0 "2026-12-23"
let fromHour, toHour = float (argument 1 "0"), float (argument 2 "24")

let folder =
    Path.Combine(
        Environment.GetFolderPath Environment.SpecialFolder.UserProfile,
        ".lmstudio",
        "server-logs",
        day.Substring(0, 7)
    )

let number (file: string) = Regex.Match(file, @"\.(\d+)\.log$").Groups[1].Value |> int

/// LM Studio still has its newest log open, so it is opened for sharing.
let linesOf (file: string) =
    seq {
        use stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
        use reader = new StreamReader(stream)

        while not reader.EndOfStream do
            yield reader.ReadLine() |> string
    }

let eventOf (line: string) =
    if line.Contains "Running chat completion" then Some Sent
    elif line.Contains "progress: 100.0%" then Some ReadDone
    elif line.Contains "Prompt processing progress" then Some Reading
    elif line.Contains "Generated prediction" || line.Contains "Finished streaming" then Some Answered
    elif line.Contains "Client disconnected" then Some Cut
    elif line.Contains "Endpoint=getLoadConfig" then Some Checked
    else None

let lines =
    Directory.GetFiles(folder, $"{day}.*.log")
    |> Array.sortBy number
    |> Seq.collect linesOf
    |> Seq.filter (fun line -> Regex.IsMatch(line, @"^\[20\d\d-") || line.Contains "_tokens\":")
    |> Seq.toArray

let events =
    lines
    |> Array.choose (fun line ->
        if Regex.IsMatch(line, @"^\[20\d\d-") then
            eventOf line
            |> Option.map (fun event -> DateTime.Parse(line.Substring(1, 19), Globalization.CultureInfo.InvariantCulture), event)
        else
            None)
    |> Array.filter (fun (at, _) -> at.TimeOfDay.TotalHours >= fromHour && at.TimeOfDay.TotalHours < toHour)

let kinds event = events |> Array.filter (fun (_, other) -> other = event) |> Array.length

/// Requests in flight after each event. Reset at a gap of a minute with nothing at all (a lost answer would stay for ever).
let steps =
    events
    |> Array.scan
        (fun (_, last: DateTime, flying) (at, event) ->
            let flying = if (at - last).TotalSeconds > 60.0 then 0 else flying

            let next =
                match event with
                | Sent -> flying + 1
                | Answered
                | Cut -> max 0 (flying - 1)
                | _ -> flying

            Some event, at, next)
        (None, DateTime.MinValue, 0)
    |> Array.tail

let gaps =
    steps
    |> Array.pairwise
    |> Array.map (fun ((event, at, flying), (_, next, _)) -> event, flying, (next - at).TotalSeconds)
    |> Array.filter (fun (_, _, seconds) -> seconds <= 60.0)

let working = gaps |> Array.sumBy (fun (_, _, seconds) -> seconds)
let share seconds = 100.0 * seconds / working

printfn "%s, %g to %g h: %d answers, %d checks (lms ps)" day fromHour toHour (kinds Answered) (kinds Checked)
printfn "working time (no silence over a minute): %.0f min" (working / 60.0)

gaps
|> Array.groupBy (fun (_, flying, _) -> min flying 3)
|> Array.sortBy fst
|> Array.iter (fun (flying, some) ->
    let seconds = some |> Array.sumBy (fun (_, _, seconds) -> seconds)
    printfn "  %d%s in flight: %5.0f min  %4.1f%%" flying (if flying = 3 then "+" else "") (seconds / 60.0) (share seconds))

let long =
    gaps |> Array.filter (fun (_, flying, seconds) -> flying = 0 && seconds >= 1.0)

printfn "  spells of nothing in flight, 1 s or more: %d" long.Length

let tokens (name: string) =
    lines
    |> Array.sumBy (fun line ->
        let found = Regex.Match(line, $"^    \"{name}\": (\\d+)")
        if found.Success then int64 found.Groups[1].Value else 0L)

if fromHour = 0.0 && toHour = 24.0 then
    printfn "tokens (whole answers only): read %d, written %d" (tokens "prompt_tokens") (tokens "completion_tokens")
