/// The danger's part of the plot step (#286, docs/design/dangers.md): the question about the page just written. Core
/// (Dangers.fs) decides who may threaten and what an answer does.
module RPGGen.Engine.DangerStep

open System.Threading.Tasks
open RPGGen.Core

/// A yes/no question in both orders, read by the first function: an agent's name, a rule, the question for an option
/// order. False on any failure.
type Ask = (Map<string, float> option list -> bool) -> string -> string -> (string list -> string) -> Task<bool>

/// Whether the page surely shows this foe, an enemy, threatening the party. The page may only show a surly guard, so
/// both are asked.
let threatens (ask: Ask) (name: string) (concept: string) (beat: string) (narration: string) =
    task {
        let! threatened =
            ask
                Dangers.threatened
                "threatcheck"
                NotebookPrompts.threatRule
                (NotebookPrompts.threatQuestion name concept narration)

        if threatened then
            return!
                ask
                    Dangers.threatened
                    "enemycheck"
                    QuestionPrompts.hostileRule
                    (NotebookPrompts.enemyQuestion name concept beat)
        else
            return false
    }

/// Whether the party surely left this foe's threat unanswered on the page.
let unanswered (ask: Ask) (name: string) (input: string) (beat: string) =
    ask Dangers.unanswered "answercheck" NotebookPrompts.answerRule (NotebookPrompts.answerQuestion name input beat)

/// The danger after the last of `pages` and its events, with the notebook as this step has moved it so far.
let step (ask: Ask) (pages: Page list) (advanced: DmNotebook) =
    task {
        let pages =
            pages
            |> List.mapi (fun index page ->
                if index = pages.Length - 1 then { page with Plotted = Some advanced } else page)

        let page = List.last pages
        let question = Dangers.question pages

        let! sure =
            match question with
            | Some(Dangers.Threatens foe) -> threatens ask foe.Name foe.Concept page.Beat page.Narration
            | Some(Dangers.Answered foe) -> unanswered ask foe.Name page.Input page.Beat
            | None -> Task.FromResult false

        return Dangers.after pages question sure
    }
