/// The danger's part of the plot step (#286, docs/design/dangers.md): the question about the page just written, and
/// the foe a filled clock brings. Core (Dangers.fs) decides who may threaten and what an answer does.
module RPGGen.Engine.DangerStep

open System.Threading.Tasks
open RPGGen.Core

type Calls =
    {
        /// A yes/no question in both orders, read by the first function: an agent's name, a rule, the question for an
        /// option order. False on any failure.
        Ask: (Map<string, float> option list -> bool) -> string -> string -> (string list -> string) -> Task<bool>
        /// Who a filled clock brings: the foes (ids) and stat blocks to choose from, and the request.
        Foe: string list * string list -> string -> Task<Result<Schema.DangerFoe, string>>
    }

/// Whether the answer to `question` about a page (the player's words, its beat, its narration) was a sure one. A foe
/// that was already there must also be an enemy: the page may only show a surly guard.
let sure (calls: Calls) (input: string) (beat: string) (narration: string) (question: Dangers.Question) =
    match question with
    | Dangers.Answered foe ->
        calls.Ask
            Dangers.unanswered
            "answercheck"
            NotebookPrompts.answerRule
            (NotebookPrompts.answerQuestion foe.Name input beat)
    | Dangers.Threatens(foe, known) ->
        task {
            let! threatened =
                calls.Ask
                    Dangers.threatened
                    "threatcheck"
                    NotebookPrompts.threatRule
                    (NotebookPrompts.threatQuestion foe.Name foe.Concept narration)

            if threatened && known then
                return!
                    calls.Ask
                        Dangers.threatened
                        "enemycheck"
                        QuestionPrompts.hostileRule
                        (NotebookPrompts.enemyQuestion foe.Name foe.Concept beat)
            else
                return threatened
        }

/// Whether a filled clock surely brings a foe on the party, at this place after a page with this summary.
let brings (calls: Calls) (clock: string) (steps: string list) (place: string) (placeText: string) (lastPage: string) =
    calls.Ask
        Dangers.threatened
        "clockcheck"
        NotebookPrompts.clockRule
        (NotebookPrompts.clockQuestion clock steps place placeText lastPage)

/// A new foe made at the party's place: its id and the events.
let private made (world: World) (number: int) (foe: Newcomer) =
    let create =
        CreateCharacter
            { Name = foe.Name
              Concept = foe.Name
              Visual = foe.Look
              Description = foe.Look
              StatBlock = Some foe.StatBlock
              Attitude = Hostile
              Place = Place "here"
              Carrying = [] }

    let _, events = ArcStep.codeMade (uint64 (17 + number)) world [ create ]

    events
    |> List.tryPick (fun event ->
        match event with
        | CharacterCreated made -> Some(made.Id, events)
        | _ -> None)

/// The foe a filled clock brings, if the clock is about one: its id, and what to make it from if it is new. Neither is
/// touched yet: a page must show it first.
let private brought (calls: Calls) (pages: Page list) (world: World) (page: Page) (clock: ProgressClock) =
    task {
        let place = world.Locations[world.PartyLocation]

        let! comes = brings calls clock.Name clock.Steps place.Name place.Description page.Summary
        let blocks = Dangers.blocks world |> List.map _.Key

        if not comes || blocks.IsEmpty then
            return Ok None
        else
            let known = Dangers.known pages world
            let ids = known |> List.map (fun foe -> Id.character foe.Id)
            let! answer = calls.Foe (ids, blocks) (NotebookPrompts.foeUser world pages clock known)

            return
                answer
                |> Result.map (fun foe ->
                    let make =
                        { Name = foe.Name
                          Look = foe.Look
                          StatBlock = foe.StatBlock }

                    if foe.Who <> Schema.newFoe then
                        Some(CharacterId foe.Who, None)
                    elif Dangers.mayName world foe.Name then
                        made world page.Number make |> Option.map (fun (id, _) -> id, Some make)
                    else
                        None)
    }

/// The danger after the last of `pages`: the notebook (`advanced`, as this step has moved it so far) with it, its
/// events, and a problem for the log. `before`: the notebook before the step.
let step (calls: Calls) (pages: Page list) (before: DmNotebook) (advanced: DmNotebook) =
    task {
        match List.rev pages with
        | page :: earlier when page.Number > 0 && page.Round.IsNone ->
            let moved notebook = List.rev ({ page with Plotted = Some notebook } :: earlier)

            let pages = moved advanced
            let question = Dangers.question pages

            let! answer =
                match question with
                | Some question -> sure calls page.Input page.Beat page.Narration question
                | None -> Task.FromResult false

            let danger, moves = Dangers.after pages question answer

            // The page has shown a foe that is new: it is made now, unless the page's own ops made it.
            let events =
                match advanced.Danger, danger with
                | Some { Stage = DangerStage.Coming(_, _, Some make) },
                  Some { Foe = foe
                         Stage = DangerStage.Warned _ } ->
                    let world = Evolve.ofPages pages

                    if world.Characters.ContainsKey foe then
                        moves
                    else
                        made world page.Number make |> Option.map snd |> Option.defaultValue []
                | _ -> moves

            let notebook = { advanced with Danger = danger }

            // Only a story with no danger, and none lately, gives a filled clock its foe.
            let pages = moved notebook
            let world = Evolve.ofPages pages

            match Dangers.filled before world with
            | clock :: _ when Dangers.mayBegin pages world ->
                match! brought calls pages world page clock with
                | Ok(Some(foe, make)) -> return Dangers.coming clock foe make notebook, events, None
                | Ok None -> return notebook, events, None
                | Error error -> return notebook, events, Some $"no foe for {clock.Name}: {error}"
            | _ -> return notebook, events, None
        | _ -> return advanced, [], None
    }
