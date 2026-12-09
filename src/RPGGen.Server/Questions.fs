/// Ask the DM a question without turning a page (#120): `/ask how far is the tower?` in the quill. A rules question
/// about the party's sheets (hit points, conditions, slots, hit dice, spells) is answered by code (Core's Ask), with no
/// model call; anything else by the asker, a cheap model call on the players' view only. A question only a roll could
/// settle comes back with a `/check` command the quill offers; that check turns a page as usual. Nothing here is ever
/// stored and no time passes (DECISIONS, 9 Dec).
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
    { /// The page the answer was given on (a reply for an older page is still shown: it is about the table).
      Page: int
      Question: string
      Answer: string
      /// rules (code, from the sheets) | dm (the asker)
      Source: string
      /// The `/check` command a roll would need ("/check insight"); None when the question is answered.
      Check: string option
      /// The check's skill, as the page names it ("Insight").
      Skill: string option }

/// The people with the party now, as the party saw them (as Suggest's prompt: no concept, stats or hit points).
let private present (view: StoryView.StoryView) =
    view.People
    |> List.filter (fun person -> person.Fate = "here")
    |> List.map (fun person -> $"- {person.Name} ({person.Attitude}): {person.Description}")

/// The asker's prompt, built only from the players' view (StoryView): the players' sheet, the people with the party,
/// the journal's summaries, the latest page's words and the question. Never the model's state slice, the DM's notebook,
/// facts, lore, hidden places, the Resolver's beat or the dice seed, so an answer cannot give a secret away.
let prompt (view: StoryView.StoryView) (question: string) =
    let latestPage = view.Pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""
    Prompts.askUser view.Sheet (present view) (view.Journal |> List.map _.Summary) latestPage question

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
            if trimmed.StartsWith("/ask", StringComparison.OrdinalIgnoreCase) then trimmed.Substring(4).Trim() else trimmed

        if question = "" then Error "ask a question: /ask <question>"
        elif question.Length > maxQuestion then Error $"the question is longer than {maxQuestion} characters"
        else Ok question)

/// The reply for the model's answer: a check becomes the `/check` command code writes (Ask.checkOffer).
let ofAnswer (page: int) (question: string) (answer: Schema.TableAnswer) =
    match answer with
    | Schema.Told told ->
        { Page = page
          Question = question
          Answer = told.Answer
          Source = "dm"
          Check = None
          Skill = None }
    | Schema.NeedsCheck needed ->
        { Page = page
          Question = question
          Answer = needed.Answer
          Source = "dm"
          Check = Some(Ask.checkOffer needed.Skill)
          Skill = Some(Commands.skillName needed.Skill) }

/// POST /api/stories/{id}/ask: the DM's answer. 200 with the answer; 400 for an empty, long or unreadable question;
/// 404 for no story; 409 while a turn is being written, for a question the model must answer (a rules question is
/// answered at once: it reads only the stored sheets); 502 when the model gave no answer. As with suggestions, a
/// picture being drawn is waited for first, and a reader who leaves cancels the request and its model call.
let ask (stories: Store.StoriesRoot) (backend: Backend.Backend) (pictures: Pictures.Engraver) (id: string) : HttpHandler =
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

                                match! Scribe.isWriting (Scribe.forStory id) with
                                | true -> return! problem 409 "a turn is being written; ask when the page is done" next ctx
                                | false ->
                                    // A turn may have ended while the picture was drawn: answer on the latest page.
                                    let latest = Store.load stories id |> Result.defaultValue story
                                    let view = StoryView.ofStory latest

                                    match! backend.Ask (prompt view question) ctx.RequestAborted with
                                    | Ok answer -> return! json (ofAnswer (latest.Pages.Length - 1) question answer) next ctx
                                    | Error error -> return! problem 502 (Failures.ofError "no answer" error) next ctx
                            with
                            | :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested -> return Some ctx
                            | error -> return! problem 502 (Failures.ofException "no answer" error) next ctx
        }
