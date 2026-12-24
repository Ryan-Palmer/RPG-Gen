/// Says so when saved runs set side by side did not use the same LM Studio engine or model (#427; docs/evals.md "Never
/// across an engine change"). It warns and never refuses, so old runs stay readable.
module RPGGen.Eval.SameEngine

open System
open System.IO
open System.Text.Json
open FsToolkit.ErrorHandling
open RPGGen.Engine

/// What a run recorded of the engine it ran on. None: the run did not record it (every run before 18 Dec, #230).
type Engine =
    { Runtime: string option
      Model: string option }

/// The words at a path of fields in one of a run's JSON files.
let private textAt (path: string list) (root: JsonElement) : string option =
    path
    |> List.fold
        (fun found name ->
            found
            |> Option.bind (fun (element: JsonElement) ->
                match element.ValueKind with
                | JsonValueKind.Object ->
                    match element.TryGetProperty name with
                    | true, value -> Some value
                    | _ -> None
                | _ -> None))
        (Some root)
    |> Option.bind (fun value ->
        if value.ValueKind = JsonValueKind.String then Option.ofObj (value.GetString()) else None)

/// The engine told by the texts of a run's files, the first file that gives each part. `settings.json` holds the settings
/// themselves, the reports hold them as `Settings`; `images judge` records its model as an object with a name.
let ofFiles (files: string list) : Engine =
    let roots =
        files
        |> List.choose (fun file ->
            try
                use doc = JsonDocument.Parse file
                Some(doc.RootElement.Clone())
            with :? JsonException ->
                None)

    let first (paths: string list list) =
        roots |> List.tryPick (fun root -> paths |> List.tryPick (fun path -> textAt path root))

    { Runtime = first [ [ "Settings"; "Runtime" ]; [ "Runtime" ] ]
      Model = first [ [ "Model" ]; [ "Model"; "Name" ] ] }

/// A run folder's engine, from the files a command names.
let read (files: string list) (folder: string) : Engine =
    files
    |> List.map (fun file -> Path.Combine(folder, file))
    |> List.filter File.Exists
    |> List.map File.ReadAllText
    |> ofFiles

/// What a labelled or a story run writes its settings in.
let runFiles = [ "settings.json"; "summary.json"; "scorecard.json" ]

/// The lines to print above a comparison of these runs; none when all of them recorded one engine and one model. A run
/// with no recorded engine is named, since nobody can tell which it used; an unrecorded model is not (many reports leave
/// it out, and the app has always used one).
let warning (runs: (string * Engine) list) : string list =
    let runs = List.distinct runs

    let sides (part: Engine -> string option) =
        runs
        |> List.choose (fun (name, engine) -> part engine |> Option.map (fun value -> value, name))
        |> List.groupBy fst
        |> List.map (fun (value, named) -> value, named |> List.map snd |> String.concat ", ")

    let differ (what: string) (values: (string * string) list) =
        if values.Length < 2 then
            []
        else
            [ $"WARNING: these runs did not use the same {what}. A difference between them may come from that alone."
              for value, names in values do
                  $"  {value}: {names}"
              "  Do not judge a mark across it: repeat the base (docs/evals.md, \"Never across an engine change\")." ]

    let unrecorded =
        match runs |> List.filter (snd >> _.Runtime >> Option.isNone) |> List.map fst with
        | names when runs.Length > 1 && not names.IsEmpty ->
            let joined = String.concat ", " names
            [ $"Note: no LM Studio engine is recorded for {joined}, so it may not be the same one." ]
        | _ -> []

    differ "LM Studio engine" (sides _.Runtime) @ differ "model" (sides _.Model) @ unrecorded

/// Print the warning for these run folders, if there is one, and a blank line after it.
let warn (files: string list) (folders: string list) =
    let nameOf (folder: string) = Path.GetFileName(Path.TrimEndingDirectorySeparator folder)

    match folders |> List.map (fun folder -> string (nameOf folder), read files folder) |> warning with
    | [] -> ()
    | lines -> printfn "%s\n" (String.concat "\n" lines)
