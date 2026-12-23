/// Stops an eval run when LM Studio's loaded model is not the one the run expects (8 Dec: LM Studio crashed and
/// reloaded Gemma with its defaults, context 8192 and parallel 4, mid-run, and every later call failed).
module RPGGen.Eval.ModelGuard

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open RPGGen.Engine

/// The settings a run depends on (the same ones scripts/dev.ps1 loads Gemma with).
type Settings = { Context: int; Parallel: int }

/// What `lms ps` reported. Parallel is None if the output lacks it (then only the context is checked).
type Reading =
    | Loaded of context: int * slots: int option
    | NotLoaded
    | Unreadable of reason: string

/// The two ways Gemma is loaded (#170, Ryan 11 Dec). Play: one request at a time, as the app runs it; latency budgets
/// come only from runs in this mode. Eval: two requests at once (two evals side by side, 1.4x throughput), each with
/// the room it has in play. `scripts/dev.ps1 mode play|eval` switches between them.
type Mode =
    | Play
    | Eval

let settings mode =
    match mode with
    | Play -> { Context = 12288; Parallel = 1 }
    | Eval -> { Context = 24576; Parallel = 2 }

let modes = [ Play; Eval ]

let modeName mode =
    match mode with
    | Play -> "play"
    | Eval -> "eval"

/// The llama.cpp runtime LM Studio has selected for GGUF models, as "<name> <version>" (#230). Pure: the text of
/// `backend-preferences-v2.json`. None when the file lacks the default format or its version.
let parseRuntime (json: string) : string option =
    try
        use doc = JsonDocument.Parse json
        let root = doc.RootElement

        let text (element: JsonElement) (name: string) =
            match element.TryGetProperty name with
            | true, value when value.ValueKind = JsonValueKind.String -> Option.ofObj (value.GetString())
            | _ -> None

        let section (name: string) =
            match root.TryGetProperty name with
            | true, value when value.ValueKind = JsonValueKind.Object -> Some value
            | _ -> None

        option {
            let! defaults = section "formatDefaults"
            let! versions = section "versions"
            let! name = text defaults "gguf"
            let! version = text versions name
            return $"{name} {version}"
        }
    with _ ->
        None

/// LM Studio's runtime preference file. It is read from disk, never through the model or the server.
let runtimePreferencesPath () =
    Path.Combine(
        Environment.GetFolderPath Environment.SpecialFolder.UserProfile,
        ".lmstudio",
        ".internal",
        "backend-preferences-v2.json"
    )

/// The runtime LM Studio has selected, read at the edge; None when the file is missing or unreadable.
let readRuntime (path: string) : string option =
    try
        if File.Exists path then parseRuntime (File.ReadAllText path) else None
    with _ ->
        None

/// What a run's summary or scorecard records as `Settings`: the mode it ran under, that mode's context and parallel,
/// and the LM Studio runtime in use (#230; omitted from the JSON when unknown).
type Recorded =
    { Mode: string
      Context: int
      Parallel: int
      Runtime: string option }

let recorded mode =
    let wanted = settings mode

    { Mode = modeName mode
      Context = wanted.Context
      Parallel = wanted.Parallel
      Runtime = readRuntime (runtimePreferencesPath ()) }

/// Raised by `ensure` when the loaded model differs from the expected settings; the message names what changed.
exception ModelChanged of string

/// Pure comparison of a reading against the expected settings: Error names every difference.
let check (wanted: Settings) (reading: Reading) =
    match reading with
    | Unreadable reason -> Error $"could not read LM Studio's loaded model ({reason})"
    | NotLoaded -> Error $"{Llm.defaults.Model} is not loaded in LM Studio"
    | Loaded(context, slots) ->
        let model = Llm.defaults.Model

        [ if context <> wanted.Context then
              $"context length is {context}, expected {wanted.Context}"
          match slots with
          | Some actual when actual <> wanted.Parallel -> $"parallel is {actual}, expected {wanted.Parallel}"
          | _ -> () ]
        |> function
            | [] -> Ok()
            | changes ->
                let joined = String.concat "; " changes
                Error $"{model} was reloaded with other settings: {joined}"

/// Context and parallel from `lms ps --json` output, for our model.
let parseLmsPs (json: string) =
    try
        use doc = JsonDocument.Parse json

        doc.RootElement.EnumerateArray()
        |> Seq.tryFind (fun model ->
            match model.TryGetProperty "identifier" with
            | true, identifier -> identifier.GetString() = Llm.defaults.Model
            | _ -> false)
        |> function
            | None -> NotLoaded
            | Some model ->
                let number (name: string) =
                    match model.TryGetProperty name with
                    | true, value when value.ValueKind = JsonValueKind.Number -> Some(value.GetInt32())
                    | _ -> None

                match number "contextLength" with
                | Some context -> Loaded(context, number "parallel")
                | None -> Unreadable "no contextLength in lms ps output"
    with error ->
        Unreadable error.Message

/// What a program printed on its standard output. Both of its streams are read (the error stream too, so a full pipe
/// never stalls it, #153), and a failed run's reason carries what it said on the error stream.
let runProgram (fileName: string) (arguments: string) : Task<Result<string, string>> =
    task {
        try
            let startInfo =
                ProcessStartInfo(
                    fileName,
                    arguments,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false
                )

            match Process.Start startInfo with
            | null -> return Error $"{fileName} did not start"
            | started ->
                use program = started
                let outputRead = program.StandardOutput.ReadToEndAsync()
                let errorsRead = program.StandardError.ReadToEndAsync()
                let! output = outputRead
                let! errors = errorsRead
                do! program.WaitForExitAsync()

                return
                    if program.ExitCode = 0 then
                        Ok output
                    else
                        match errors.Trim() with
                        | "" -> Error $"{fileName} {arguments} exited {program.ExitCode}"
                        | said -> Error $"{fileName} {arguments} exited {program.ExitCode}: {said}"
        with error ->
            return Error error.Message
    }

/// The model's state and context from LM Studio's REST model list (`GET /api/v0/models`), which does not give parallel.
let parseModelList (json: string) =
    try
        use doc = JsonDocument.Parse json

        doc.RootElement.GetProperty("data").EnumerateArray()
        |> Seq.tryFind (fun model -> model.GetProperty("id").GetString() = Llm.defaults.Model)
        |> function
            | None -> NotLoaded
            | Some model ->
                match model with
                | Prop "state" state when state.GetString() <> "loaded" -> NotLoaded
                | Prop "loaded_context_length" context -> Loaded(context.GetInt32(), None)
                | _ -> Unreadable "no loaded_context_length in the model list"
    with error ->
        Unreadable error.Message

let private runLmsPs () =
    task {
        match! runProgram "lms" "ps --json" with
        | Ok output -> return parseLmsPs output
        | Error reason -> return Unreadable reason
    }

/// Read the loaded model's settings with `lms ps --json` (the REST model list has no parallel).
let read () = runLmsPs ()

/// A guard: reads (with the given reading function, a fake in tests) and checks against the settings.
let guard (wanted: Settings) (reading: unit -> Task<Reading>) : unit -> Task<Result<unit, string>> =
    fun () -> task { let! current = reading () in return check wanted current }

/// The mode a reading is in: only the play or the eval settings pass (a reading without parallel is told by its
/// context). Error names what is loaded and both modes.
let modeOf (reading: Reading) : Result<Mode, string> =
    match modes |> List.tryFind (fun mode -> check (settings mode) reading |> Result.isOk) with
    | Some mode -> Ok mode
    | None ->
        let loaded =
            match reading with
            | Loaded(context, Some slots) -> $"{Llm.defaults.Model} is loaded with context {context}, parallel {slots}"
            | Loaded(context, None) -> $"{Llm.defaults.Model} is loaded with context {context}"
            | NotLoaded -> $"{Llm.defaults.Model} is not loaded in LM Studio"
            | Unreadable reason -> $"could not read LM Studio's loaded model ({reason})"

        let wanted =
            modes
            |> List.map (fun mode ->
                let pair = settings mode
                $"{modeName mode} (context {pair.Context}, parallel {pair.Parallel})")
            |> String.concat " or "

        Error $"{loaded}; a run needs {wanted}"

let private reloadHint = "Load Gemma with scripts/dev.ps1 mode play (or mode eval) and rerun."

/// Run the guard; raise `ModelChanged` naming what changed. `where` says at which point ("before the run", "before item 4").
let ensure (verify: unit -> Task<Result<unit, string>>) (where: string) =
    task {
        match! verify () with
        | Ok() -> ()
        | Error message -> raise (ModelChanged $"run stopped {where}: {message}. {reloadHint}")
    }

/// The mode Gemma is loaded in at the start of a run (read with the given function, a fake in tests); raise
/// `ModelChanged` if it is in neither. The run then checks against this mode only (`pinned`), so a reload into the
/// other mode mid-run stops it rather than mixing settings in one run.
let start (reading: unit -> Task<Reading>) (where: string) =
    task {
        let! current = reading ()

        match modeOf current with
        | Ok mode -> return mode
        | Error message -> return raise (ModelChanged $"run stopped {where}: {message}. {reloadHint}")
    }

/// A guard held to one mode.
let pinned (mode: Mode) (reading: unit -> Task<Reading>) = guard (settings mode) reading

/// The mode Gemma is loaded in now (`lms ps`), for the start of a live run.
let detect (where: string) = start read where

/// LM Studio's REST model list: each model's state and loaded context.
let modelListUrl = "http://127.0.0.1:1234/api/v0/models"

let private listClient = lazy (new HttpClient(Timeout = TimeSpan.FromSeconds 10.0))

/// The loaded context from the REST model list (about 0.02 s); `lms ps` when the list cannot be read. `lms ps` takes 2 to
/// 3 s on a busy machine, and before every item it left a lane waiting (#366).
let private readQuickly () =
    task {
        let! listed =
            task {
                try
                    let! json = listClient.Value.GetStringAsync modelListUrl
                    return parseModelList json
                with error ->
                    return Unreadable error.Message
            }

        match listed with
        | Unreadable _ -> return! read ()
        | reading -> return reading
    }

/// The live guard for a run in `mode`, cheap enough to call before every item: `detect` has read parallel at the start,
/// and each mode has its own context, so the context alone shows a reload into another mode or LM Studio's defaults.
let live (mode: Mode) = pinned mode readQuickly


// ---------- One model alone (the story judge, docs/evals.md "Story-quality judge") ----------

/// Every model `lms ps --json` lists: its identifier and loaded context (0 when not given).
let parseLoaded (json: string) : Result<(string * int) list, string> =
    try
        use doc = JsonDocument.Parse json

        doc.RootElement.EnumerateArray()
        |> Seq.map (fun model ->
            let identifier =
                match model.TryGetProperty "identifier" with
                | true, identifier -> identifier.GetString() |> Option.ofObj |> Option.defaultValue "?"
                | _ -> "?"

            let context =
                match model.TryGetProperty "contextLength" with
                | true, value when value.ValueKind = JsonValueKind.Number -> value.GetInt32()
                | _ -> 0

            identifier, context)
        |> List.ofSeq
        |> Ok
    with error ->
        Error error.Message

/// `model` must be loaded with at least `minContext`, and nothing else loaded (two big models do not fit the 31.5 GB
/// ceiling, and a judge must not run beside the writer). Error says what to unload or load.
let alone (model: string) (minContext: int) (loaded: Result<(string * int) list, string>) =
    match loaded with
    | Error reason -> Error $"could not read LM Studio's loaded models ({reason})"
    | Ok models ->
        let others = models |> List.filter (fun (identifier, _) -> identifier <> model) |> List.map fst

        [ match models |> List.tryFind (fun (identifier, _) -> identifier = model) with
          | None -> $"{model} is not loaded (lms load {model} -c {minContext} --gpu max --parallel 1)"
          | Some(_, context) when context < minContext ->
              $"{model} is loaded with context {context}, needs at least {minContext}"
          | Some _ -> ()
          for other in others do
              $"{other} is also loaded (lms unload {other})" ]
        |> function
            | [] -> Ok()
            | problems -> Error(String.concat "; " problems)

/// `lms ps --json`, every loaded model.
let readLoaded () =
    task {
        match! runProgram "lms" "ps --json" with
        | Ok output -> return parseLoaded output
        | Error reason -> return Error reason
    }

/// A guard that `model` is loaded alone (the story judge).
let aloneGuard (model: string) (minContext: int) (reading: unit -> Task<Result<(string * int) list, string>>) =
    fun () -> task { let! loaded = reading () in return alone model minContext loaded }
