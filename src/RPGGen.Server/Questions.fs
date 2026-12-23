/// Ask the DM a question without turning a page (#120): `/ask how far is the tower?` in the quill. A rules question
/// about the party's sheets (hit points, conditions, slots, hit dice, spells) is answered by code (Core's Ask), with no
/// model call; anything else by the asker, a cheap model call on the players' view only. A question only a roll could
/// settle comes back with a `/check` command the quill offers; that check turns a page as usual. A model's answer is
/// stored as an aside on the latest page (Store.appendAside), with any new facts it told as ops that Core checked
/// (Ask.settle), so later pages keep to them; a refused fact makes the answer "you can't tell from here". No time
/// passes (DECISIONS, 9 Dec).
module RPGGen.Server.Questions

open System
open System.IO
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// The longest question the quill sends.
let maxQuestion = 300

/// The request's body: the question, without the `/ask`.
type Request = { Question: string option }

/// What the page gets: the answer, who gave it, and the check offered (a `/check` command), if any.
type Reply =
    {
        /// The page the answer was given on (a reply for an older page is still shown: it is about the table).
        Page: int
        Question: string
        Answer: string
        /// rules (code, from the sheets) | dm (the asker)
        Source: string
        /// The `/check` command a roll would need ("/check insight"); None when the question is answered.
        Check: string option
        /// The check's skill, as the page names it ("Insight").
        Skill: string option
    }

/// The people with the party now, as the party saw them (as Suggest's prompt: no concept, stats or hit points).
let private present (view: StoryView.StoryView) =
    view.People
    |> List.filter (fun person -> person.Fate = "here")
    |> List.map (fun person ->
        $"- {person.Name}{StoryView.bracket person.Pronouns} ({person.Attitude}): {person.Description}")

/// What was told at the table before (the latest `TablePrompts.tableHistory` answers): each question and answer, and the
/// facts and lore it set. Told to the players, so theirs to know.
let told (pages: Page list) =
    pages
    |> List.collect (fun page -> page.Asides |> Option.defaultValue [])
    |> fun asides -> asides |> List.skip (max 0 (asides.Length - TablePrompts.tableHistory))
    |> List.collect (fun aside ->
        [ $"- Asked: {aside.Question.Trim()} Answered: {aside.Answer.Trim()}"
          for event in aside.Events do
              match event with
              | FactSet(key, value) -> $"  Fact: {key} = {value}"
              | LoreAdded text -> $"  Lore: {text}"
              | DescriptionUpdated(_, text) -> $"  Described: {text}"
              | _ -> () ])

/// What a table answer may describe, as "id: name": the visible people, items and quests (Ask.visible), the same ids
/// as the asker's schema (Schema.tableIds). `world` is the players' view (PlayersView.world), as the schema's is.
let describable (world: World) =
    let characters, items, quests = Ask.visible world

    [ for id in characters do
          match world.Characters.TryFind id with
          | Some character -> $"- {Id.character id}: {character.Name}"
          | None -> ()
      for id in items do
          match world.Items.TryFind id with
          | Some item -> $"- {Id.item id}: {item.Name}"
          | None -> ()
      for id in quests do
          match world.Quests.TryFind id with
          | Some quest -> $"- {Id.quest id}: {quest.Title}"
          | None -> () ]

/// The asker's prompt, built only from the players' view (StoryView): the players' sheet, the people with the party,
/// the journal's summaries, the latest page's words, what was told at the table, what may be described, and the
/// question. Never the model's state slice, the DM's notebook, facts or lore the Resolver set, hidden places, the
/// Resolver's beat or the dice seed, so an answer cannot give a secret away.
let prompt (story: Store.Story) (question: string) =
    let view = StoryView.ofStory story
    let latestPage = view.Pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

    TablePrompts.askUser
        view.TableSheet
        (present view)
        (view.Journal |> List.map _.Summary)
        latestPage
        (told story.Pages)
        (describable (PlayersView.world story.Pages story.World))
        question

/// The question from a request body (any leading `/ask` dropped), or why it is refused.
let questionOf (body: string) : Result<string, string> =
    let parsed =
        if String.IsNullOrWhiteSpace body then
            Ok ""
        else
            Json.deserialize<Request> body
            |> Result.map (fun request -> request.Question |> Option.defaultValue "")
            |> Result.mapError (fun _ -> "the question could not be read")

    parsed
    |> Result.bind (fun text ->
        let trimmed = text.Trim()

        let question =
            if trimmed.StartsWith("/ask", StringComparison.OrdinalIgnoreCase) then
                trimmed.Substring(4).Trim()
            else
                trimmed

        if question = "" then
            Error "ask a question: /ask <question>"
        elif question.Length > maxQuestion then
            Error $"the question is longer than {maxQuestion} characters"
        else
            Ok question)

/// The aside for the model's answer: its new facts checked and decided against the world (Ask.settle). A check offers
/// no facts.
let settle (world: World) (question: string) (answer: Schema.TableAnswer) =
    match answer with
    | Schema.Told told -> Ask.settle world question told.Answer told.NewFacts
    | Schema.NeedsCheck needed -> Ask.settle world question needed.Answer []

/// The aside with what its answer uncovered on the map (#340): it may name a place for the first time.
let private onTheMap (pages: Page list) (aside: Aside) =
    let told =
        pages
        |> List.mapi (fun index page ->
            if index = pages.Length - 1 then
                { page with
                    Asides = Some((page.Asides |> Option.defaultValue []) @ [ aside ]) }
            else
                page)

    { aside with
        Events = aside.Events @ (Chart.drawn told |> Option.toList) }

/// The reply for a stored aside: a check becomes the `/check` command code writes (Ask.checkOffer).
let ofAside (page: int) (answer: Schema.TableAnswer) (aside: Aside) =
    let check =
        match answer with
        | Schema.NeedsCheck needed -> Some needed.Skill
        | Schema.Told _ -> None

    { Page = page
      Question = aside.Question
      Answer = aside.Answer
      Source = "dm"
      Check = check |> Option.map Ask.checkOffer
      Skill = check |> Option.map Commands.skillName }

/// POST /api/stories/{id}/ask: the DM's answer. 200 with the answer; 400 for an empty, long or unreadable question;
/// 404 for no story; 409 while a turn is being written or torn out, for a question the model must answer (a rules
/// question is answered at once: it reads only the stored sheets, and is not stored); 503 when the story's scribe does
/// not answer, as for a turn; 502 when the model gave no answer. A model's answer holds the story's pen from before the story is read until its aside is stored, so no page
/// is written or torn out meanwhile. As with suggestions, a picture being drawn is waited for first, and a reader who
/// leaves cancels the request and its model call (nothing is stored then).
let ask
    (stories: Store.StoriesRoot)
    (backend: Backend.Backend)
    (pictures: Pictures.Engraver)
    (id: string)
    : HttpHandler =
    fun next ctx ->
        task {
            use reader = new StreamReader(ctx.Request.Body)
            let! body = reader.ReadToEndAsync()

            if not (Store.exists stories id) then
                return! problem 404 $"no story '{id}'" next ctx
            else
                match questionOf body with
                | Error reason -> return! problem 400 reason next ctx
                | Ok question ->
                    match Store.load stories id with
                    | Error error -> return! problem 404 error next ctx
                    | Ok story when story.Pages.IsEmpty ->
                        return! problem 404 $"story '{id}' has no opening page (its opening failed)" next ctx
                    | Ok story ->
                        let page = story.Pages.Length - 1

                        match Ask.answer story.World (Commands.defaultActor story.World) question with
                        | Some answer ->
                            return!
                                json
                                    { Page = page
                                      Question = question
                                      Answer = answer
                                      Source = "rules"
                                      Check = None
                                      Skill = None }
                                    next
                                    ctx
                        | None ->
                            try
                                do! (Pictures.settled pictures).WaitAsync(ctx.RequestAborted)

                                // Awaited like a page's last steps: a tear-out, a fork, an offer or a turn asked for
                                // meanwhile waits for the answer rather than be refused (#361).
                                return!
                                    Pictures.drawing pictures (fun () ->
                                        task {
                                            let scribe = Scribe.forStory id

                                            match! Scribe.claim scribe with
                                            | Error Scribe.Busy ->
                                                return!
                                                    problem
                                                        409
                                                        "a turn is being written; ask when the page is done"
                                                        next
                                                        ctx
                                            | Error refusal -> return! refused refusal next ctx
                                            | Ok claim ->
                                                try
                                                    // Read again under the pen: a turn may have ended while the picture was drawn.
                                                    match Store.load stories id with
                                                    | Error error -> return! problem 404 error next ctx
                                                    | Ok latest ->
                                                        let page = latest.Pages.Length - 1

                                                        let schema =
                                                            Schema.tableReply (
                                                                PlayersView.world latest.Pages latest.World
                                                            )

                                                        match!
                                                            backend.Ask
                                                                schema
                                                                (prompt latest question)
                                                                ctx.RequestAborted
                                                        with
                                                        | Error error ->
                                                            return!
                                                                problem
                                                                    502
                                                                    (Failures.ofError "no answer" error)
                                                                    next
                                                                    ctx
                                                        | Ok answer ->
                                                            let aside =
                                                                settle latest.World question answer
                                                                |> onTheMap latest.Pages

                                                            match Store.appendAside stories id page aside with
                                                            | Ok() -> return! json (ofAside page answer aside) next ctx
                                                            | Error error -> return! problem 500 error next ctx
                                                finally
                                                    Scribe.release scribe claim
                                        })
                            with
                            | :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested ->
                                return Some ctx
                            | error -> return! problem 502 (Failures.ofException "no answer" error) next ctx
        }
