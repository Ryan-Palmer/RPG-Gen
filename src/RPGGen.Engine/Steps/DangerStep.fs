/// The danger's part of the plot step (#286, docs/design/dangers.md): the question about the page just written. Core
/// (Dangers.fs) decides who may threaten and what an answer does.
module RPGGen.Engine.DangerStep

open System.Threading.Tasks
open RPGGen.Core

/// A yes/no question in both orders, read by the first function: an agent's name, a rule, the question for an option
/// order. False on any failure.
type Ask = (Map<string, float> option list -> bool) -> string -> string -> (string list -> string) -> Task<bool>

/// Whether the page surely shows this foe threatening the party.
let private shown (ask: Ask) (name: string) (concept: string) (narration: string) =
    ask
        Dangers.threatened
        "threatcheck"
        NotebookPrompts.threatRule
        (NotebookPrompts.threatQuestion name concept narration)

/// Whether the page surely shows one who was already there, an enemy, threatening the party. The page may only show a
/// surly guard, so both are asked.
let threatens (ask: Ask) (name: string) (concept: string) (beat: string) (narration: string) =
    task {
        let! threatened = shown ask name concept narration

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

/// A clock's new foe made at the party's place: its id and the events.
let private made (world: World) (number: int) (foe: Newcomer) =
    let (FoeKind kind) = foe.Kind

    let create =
        CreateCharacter
            { Name = foe.Name
              Concept = foe.Name
              Visual = foe.Look
              Description = foe.Look
              StatBlock = Some kind
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let _, events = ArcStep.codeMade (uint64 (17 + number)) world [ create ]

    events
    |> List.tryPick (fun event ->
        match event with
        | CharacterCreated made -> Some(made.Id, events)
        | _ -> None)

/// The notebook after the last of `pages` with its danger moved, and the danger's events. `before`: the notebook
/// before the step; `advanced`: as this step has moved it so far.
let step (ask: Ask) (pages: Page list) (before: DmNotebook) (advanced: DmNotebook) =
    task {
        match List.rev pages with
        | page :: earlier when page.Number > 0 && page.Round.IsNone ->
            let recorded notebook events =
                let page =
                    { page with
                        Plotted = Some notebook
                        Arced =
                            if List.isEmpty events then page.Arced else Some(Option.defaultValue [] page.Arced @ events) }

                List.rev (page :: earlier)

            let pages = recorded advanced []
            let world = Evolve.ofPages pages
            let question = Dangers.question pages

            let! sure =
                match question with
                | Some(Dangers.Threatens(foe, true)) -> threatens ask foe.Name foe.Concept page.Beat page.Narration
                | Some(Dangers.Threatens(foe, false)) -> shown ask foe.Name foe.Concept page.Narration
                | Some(Dangers.Answered foe) -> unanswered ask foe.Name page.Input page.Beat
                | None -> Task.FromResult false

            let danger, moves = Dangers.after pages question sure

            // The page has shown a clock's new foe: it is made now, unless the page's own ops made it.
            let events =
                match advanced.Danger, danger with
                | Some { Stage = DangerStage.Coming(_, _, Some make) },
                  Some { Foe = foe
                         Stage = DangerStage.Warned _ } when not (world.Characters.ContainsKey foe) ->
                    made world page.Number make |> Option.map snd |> Option.defaultValue []
                | _ -> moves

            let notebook = { advanced with Danger = danger }

            // Then the foe of a clock that has just filled (#315): on its way, and touched by nothing until a page shows it.
            let pages = recorded notebook events
            let world = Evolve.ofPages pages

            let coming =
                match Dangers.arriving before pages world with
                | Some(step, Choice1Of2 foe) -> Some(step, foe, None)
                | Some(step, Choice2Of2 make) ->
                    made world page.Number make |> Option.map (fun (foe, _) -> step, foe, Some make)
                | None -> None

            match coming with
            | Some(step, foe, make) -> return Dangers.coming step foe make notebook, events
            | None -> return notebook, events
        | _ -> return advanced, []
    }
