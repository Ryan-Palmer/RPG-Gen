/// The DM's notebook on the server (#30, docs/design/dm-notebook.md). After a page is stored (and after its picture, its
/// reading and its chronicle entry, so the plot step never runs beside FLUX.3 or the voice), the plot step moves the
/// notebook on (PlotStep.plotStep) and the result is recorded in notebook.jsonl. It runs while the turn still holds the
/// story's pen and the next turn waits for it (Pictures.settled), so the Resolver's note never depends on a race.
/// Nothing is sent to the page: the notebook is the DM's. A step that fails never costs the page: the reason goes to
/// the log, the notebook stays as it was, and the step is tried once more before the next turn, as is one the server
/// stopped before (#324, Pictures.finishLastPage). If that fails too, code does what it can alone (`lastResort`). A plotter that fails or runs out of time is not a failed step (#191):
/// the notebook as code moved it is still recorded.
module RPGGen.Server.Plots

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

/// Move the notebook on after the last of the pages and record it. `writing` is called when the step begins to write an act
/// (`telling`): the one part of it that takes long.
type Plotter = StoryHeader -> Page list -> (unit -> unit) -> Task<unit>

/// `calls` that say so when an act is about to be written, the next part of the tale: the next turn waits for it, about half
/// a minute to a minute, and the reader is told what is being made (docs/design/dm-notebook.md).
let telling (writing: unit -> unit) (calls: PlotStep.Plotter) : PlotStep.Plotter =
    { calls with
        Arc =
            calls.Arc
            |> Option.map (fun writer ->
                { writer with
                    Detail =
                        fun nodes prompt ct ->
                            writing ()
                            writer.Detail nodes prompt ct
                    Act =
                        fun nodes places prompt ct ->
                            writing ()
                            writer.Act nodes places prompt ct }) }

/// How long one step may take (a few one-word questions and at most one plan), the server's own deadline. The plan
/// has its own, shorter one inside the step (PlotStep.planDeadline, #191). Either one passing during the plan keeps
/// the moved notebook; this one passing during the questions, before anything moved, fails the step.
let deadline = TimeSpan.FromMinutes 3.0

let private recording
    (plotStep: (unit -> unit) -> Page list -> CancellationToken -> Task<PlotStep.PlotStep>)
    (root: Store.StoriesRoot)
    (log: Log.Note -> unit)
    : Plotter =
    fun header pages writing ->
        task {
            let number = pages |> List.tryLast |> Option.map _.Number |> Option.defaultValue 0
            let trouble (what: string) (why: string) = log (Log.because $"story {header.Id}, page {number}: {what}" why)

            try
                use limit = new CancellationTokenSource(deadline)
                // No WaitAsync here: the step keeps to the deadline itself and, once code has moved the notebook,
                // returns it (#191) rather than throwing it away.
                let! step = plotStep writing pages limit.Token
                step.Problem |> Option.iter (fun problem -> trouble "the plotter wrote nothing" problem)
                step.LookProblems |> List.iter (fun problem -> trouble "the look writer" problem)

                // A step that changed nothing is recorded too, with the notebook as it stands: the line says that the
                // step has run (Pictures.finishLastPage, #324).
                let notebook = step.Notebook |> Option.defaultWith (fun () -> (Evolve.ofPages pages).Notebook)

                match Store.appendPlot root header.Id number notebook (step.Arc @ step.Looks) with
                | Ok() -> ()
                | Error error -> trouble "the plot step was not kept" error
            with error ->
                trouble "no plot step" error.Message
        }

/// A plotter asking `calls` (the model, or a fake) and recording in `root`; `log` hears what went wrong.
let recorder (calls: PlotStep.Plotter) = recording (fun writing -> PlotStep.plotStep (telling writing calls))

/// The plotter for a page whose step has failed twice: code does what it can with no model.
let lastResort (calls: PlotStep.Plotter) = recording (fun _ -> PlotStep.stepAlone calls)
