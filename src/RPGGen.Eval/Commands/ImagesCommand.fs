/// The `images calibrate` and `images label` commands.
module RPGGen.Eval.ImagesCommand

open System
open System.IO
open System.Text.Json
open RPGGen.Engine

/// `images calibrate`: with `--sweep` or `--threshold`, the threshold report, or for a planted-fault run (#114,
/// docs/evals.md "Planted faults") only the fault lines, which keep each story folder apart (the usual sweep's answers
/// merge a planted portrait with its twin); without either, the calibration itself.
let calibrate (run: string) (judgedName: string option) (sweep: bool) (threshold: float option) =
    if not (sweep || threshold.IsSome) then
        Images.calibrate Context.repoRoot run judgedName
    elif File.Exists(Faults.runSetFile (RunsRoot.resolve Context.repoRoot run)) then
        match Faults.calibrateLines Context.repoRoot (RunsRoot.resolve Context.repoRoot run) judgedName with
        | Ok lines ->
            lines |> List.iter (printfn "%s")
            0
        | Error error ->
            eprintfn "%s" error
            2
    else
        Images.calibrationReport Context.repoRoot run judgedName threshold


/// `images label`: Ryan's portrait labels (#114), a page on 127.0.0.1 that saves to
/// evals/images/calibration-portraits.json; with `--faults`, the label page for a planted-fault run (no "no" target
/// is shown).
let labelPortraits (folder: string) (faults: bool) (all: bool) (out: string option) (port: int option) openPage =
    let out = out |> Option.defaultValue (Images.portraitLabelsFile Context.repoRoot)
    let port = port |> Option.defaultValue PortraitLabels.defaultPort

    if faults then
        match Images.source folder with
        | Ok source -> Context.wait (Faults.label source out port openPage)
        | Error error ->
            eprintfn "%s" error
            2
    else
        // Only the frozen sample's yes and no answers leave the page; the label file is resumed, never dropped.
        match Images.source folder, Images.readCalibrationFile (Images.calibrationFile Context.repoRoot) with
        | Ok source, Ok frozen -> Context.wait (PortraitLabels.run source all frozen out port openPage)
        | Error error, _
        | _, Error error ->
            eprintfn "%s" error
            2
