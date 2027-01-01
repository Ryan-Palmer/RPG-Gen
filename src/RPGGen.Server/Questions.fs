/// Ask the DM a question without turning a page (#120): `/ask how far is the tower?` in the quill. A rules question
/// about the party's sheets (hit points, conditions, slots, hit dice, spells) is answered by code (Core's Ask), with no
/// model call; anything else by the asker, a cheap model call on the players' view only. A question only a roll could
/// settle comes back with a `/check` command the quill offers; that check turns a page as usual. A model's answer is
/// stored as an aside on the latest page (Store.appendAside), with any new facts it told as ops that Core checked
/// (Ask.settle), so later pages keep to them; a refused fact makes the answer "you can't tell from here". No time
/// passes (DECISIONS, 9 Dec).
module RPGGen.Server.Questions

open System
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// The longest question the quill sends: its own limit, since a turn's words may turn out to be a question.
let maxQuestion = 2000

/// The request's body: the question, without the `/ask`.
/// `At`: the place that the map's "We are already there" was pressed for (#589).
type Request =
    { Question: string option
      At: string option }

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

/// What was told at the table before (the latest `TablePrompts.tableHistory` answers): the facts and lore that each set, and
/// the question and answer themselves when they were asked on the latest page or say how somebody or something looks. Any other
/// older answer tells of a page long past ("you have not yet followed the trail"), and was told again as if it were so now
/// (#582). What is older has its page's number: a fact may be where they were then. Told to the players, so theirs to know. Not a description's own text: its event holds all that was written of the
/// person before, which the players may not know, and the answer says the new detail.
let told (pages: Page list) =
    let last = pages |> List.tryLast |> Option.map _.Number

    [ for page in pages do
          for aside in page.Asides |> Option.defaultValue [] do
              page.Number, aside ]
    |> fun asides -> asides |> List.skip (max 0 (asides.Length - TablePrompts.tableHistory))
    |> List.collect (fun (number, aside) ->
        let isNow = Some number = last
        let on = if isNow then "" else $" (page {number})"

        [ if isNow || aside.Events |> List.exists _.IsDescriptionUpdated then
              $"- Asked{on}: {TablePrompts.tidyQuestion aside.Question} Answered: {aside.Answer.Trim()}"
          for event in aside.Events do
              match event with
              | FactSet(key, value) -> $"  Fact{on}: {key} = {value}"
              | LoreAdded text -> $"  Lore{on}: {text}"
              | _ -> () ])

/// What a table answer may describe, as "id: name": the visible people, items and quests (Ask.visible), the same ids
/// as the asker's schema (Schema.tableIds). `world`: `describedIn`, as the schema's is.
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

/// The jobs the players heard of and have not taken, each with its pay as it was told: the page that told it may be long past.
let jobs (isKnown: CharacterId -> bool) (pages: Page list) =
    JobOffer.heard pages
    |> List.map (fun job ->
        let asker = if isKnown job.Who then job.Asker else "Somebody whose name they do not know"
        let veil = Strangers.veil (Strangers.ofPages pages)
        $"- {asker}: {veil job.Goal} {veil job.Pay}")

/// Whom the party has met, companions apart: the page's own list, so nobody is named whom the players do not know.
let private metIn (story: Store.Story) (view: StoryView.StoryView) : AskKnown.Met list =
    view.People
    |> List.filter (fun person -> not (story.World.Party |> List.contains (CharacterId person.Id)))
    |> List.map (fun person ->
        { Id = CharacterId person.Id
          Name = person.Name
          Place = person.LastSeenAt
          IsHere = person.Fate = "here" || (person.Fate = "bound" && person.Ask.IsSome)
          IsDead = person.Life = "dead" })

/// The players' world for the ids above, with no strangers in it (#582): the id of one is made from the name.
let describedIn (story: Store.Story) =
    let strangers = Strangers.ofStory story.Pages story.World
    let world = Strangers.known story.Pages story.World

    { world with
        Characters = world.Characters |> Map.filter (fun id _ -> not (strangers.Called.ContainsKey id)) }

/// The party's checks on the latest page, each with its result: the players saw the dice, and the page's words do not say
/// that one was rolled (#646).
let checks (story: Store.Story) =
    let name (id: CharacterId) = story.World.Characters.TryFind id |> Option.map _.Name

    [ for page in story.Pages |> List.tryLast |> Option.toList do
          for roll in page.Rolls do
              match roll with
              | Checked(who, SkillCheck skill, _, _, isWon) when story.World.Party |> List.contains who ->
                  match name who with
                  | Some hero ->
                      let result = if isWon then "succeeded" else "failed"
                      $"- {hero}: a check of {Commands.skillName skill}, {result}"
                  | None -> ()
              | _ -> () ]

/// The asker's prompt, built only from the players' view (StoryView): the players' sheet, the people with the party,
/// the story so far (written from what they read), the latest page's words and checks, what was told at the table, what may be described, and the
/// question. Never the model's state slice, the DM's notebook, facts or lore the Resolver set, hidden places, the
/// Resolver's beat or the dice seed, so an answer cannot give a secret away.
let prompt (story: Store.Story) (question: string) =
    let view = StoryView.ofStory story
    let latestPage = view.Pages |> List.tryLast |> Option.map _.Narration |> Option.defaultValue ""

    // The captions as the book has them: code's notes in them are for the storyteller.
    let asTold =
        story.Pages
        |> List.map (fun page ->
            { page with
                Summary = BookCaption.ofSummary page.Summary })

    TablePrompts.askUser
        view.TableSheet
        (Suggest.present view)
        (Slice.storySoFar (Slice.withShortAccount asTold)
         |> List.map (Strangers.veil (Strangers.ofPages story.Pages)))
        latestPage
        (checks story)
        (Ask.spellsAsked (story.World.Party |> List.choose story.World.Characters.TryFind) question
         |> List.map (sprintf "- %s"))
        (jobs (AskKnown.isKnown story.World (metIn story view)) story.Pages)
        (Writings.all story.World
         |> List.map (fun said -> $"- {Strangers.veil (Strangers.ofPages story.Pages) said}"))
        (LookBack.passages story.Pages question)
        (told story.Pages |> List.map (Strangers.veil (Strangers.ofPages story.Pages)))
        (describable (describedIn story))
        question

/// What code answers of the question, and what is left for the DM (Core's AskKnown).
let known (story: Store.Story) (question: string) : AskKnown.Answered =
    let veil = Strangers.veil (Strangers.ofPages story.Pages)
    let answered = AskKnown.answer story.Pages (metIn story (StoryView.ofStory story)) question

    { answered with
        Parts = answered.Parts |> List.map (fun (part, answer) -> part, veil answer) }

/// The question from a request body (any leading `/ask` dropped), or why it is refused.
let questionOf (body: string) : Result<string * LocationId option, string> =
    let parsed =
        if String.IsNullOrWhiteSpace body then
            Ok("", None)
        else
            Json.deserialize<Request> body
            |> Result.map (fun request ->
                request.Question |> Option.defaultValue "", request.At |> Option.map LocationId)
            |> Result.mapError (fun _ -> "the question could not be read")

    parsed
    |> Result.bind (fun (text, at) ->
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
            Ok(question, at))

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
let ofAside (world: World) (page: int) (answer: Schema.TableAnswer) (aside: Aside) =
    let check =
        match answer with
        | Schema.NeedsCheck needed -> Some needed.Skill
        | Schema.Told _ -> None

    { Page = page
      Question = aside.Question
      Answer = aside.Answer
      Source = "dm"
      Check = check |> Option.map (Ask.checkOffer world aside.Question)
      Skill = check |> Option.map Commands.skillName }

/// The answer to a player who says where the party is (#589), under the story's pen: read again there, since a page may have come
/// meanwhile. Only a place that changes is stored.
let private whereTheyAre stories id question (at: LocationId option) : HttpHandler =
    fun next ctx ->
        task {
            let scribe = Scribe.forStory id

            match! Scribe.claim scribe with
            | Error Scribe.Busy -> return! problem 409 "a turn is being written; say it when the page is done" next ctx
            | Error refusal -> return! refused refusal next ctx
            | Ok claim ->
                try
                    match Store.load stories id with
                    | Error error -> return! problem 404 error next ctx
                    | Ok latest when lostOpening latest -> return! problem 409 tellNoOpening next ctx
                    | Ok latest ->
                        let page = latest.Pages.Length - 1

                        let reply answer : HttpHandler =
                            json
                                { Page = page
                                  Question = question
                                  Answer = answer
                                  Source = "dm"
                                  Check = None
                                  Skill = None }

                        let said =
                            match at with
                            // Only what the map shows: the page sends the place, and an answer names it.
                            | Some place ->
                                (Chart.ofPages latest.Pages latest.World).Places
                                |> List.tryFind (fun shown -> shown.Id = place)
                                |> Option.map (_.Id >> AlreadyThere.At)
                            | None -> AlreadyThere.read latest.Pages latest.World question

                        match said with
                        | None -> return! problem 409 "the story has no such place now" next ctx
                        | Some(AlreadyThere.OneOf places) ->
                            return! reply (AlreadyThere.which latest.World places) next ctx
                        | Some(AlreadyThere.At place) ->
                            let aside = AlreadyThere.answer latest.Pages latest.World question place

                            if aside.Events.IsEmpty then
                                // Who holds them may have no name that the players know.
                                let veiled = Strangers.veil (Strangers.ofPages latest.Pages) aside.Answer
                                return! reply veiled next ctx
                            else
                                match Store.appendAside stories id page (onTheMap latest.Pages aside) with
                                | Ok() -> return! reply aside.Answer next ctx
                                | Error error -> return! problem 500 error next ctx
                finally
                    Scribe.release scribe claim
        }

/// The model's answer, made under the story's pen: from before the story is read until the aside is stored. Of a question
/// that code answers in part (`parts`), the DM is asked the rest and the aside holds only that: what code says goes stale,
/// and the DM would read it again under "told before".
let private fromTheDm
    stories
    (backend: Backend.Backend)
    id
    (asked: string)
    (parts: (string * string) list)
    question
    : HttpHandler =
    fun next ctx ->
        task {
            let scribe = Scribe.forStory id

            match! Scribe.claim scribe with
            | Error Scribe.Busy -> return! problem 409 "a turn is being written; ask when the page is done" next ctx
            | Error refusal -> return! refused refusal next ctx
            | Ok claim ->
                try
                    // Read again under the pen: a turn may have ended while the picture was drawn.
                    match Store.load stories id with
                    | Error error -> return! problem 404 error next ctx
                    | Ok latest when lostOpening latest -> return! problem 409 tellNoOpening next ctx
                    | Ok latest ->
                        let page = latest.Pages.Length - 1
                        let schema = Schema.tableReply (describedIn latest)

                        match! backend.Ask schema (prompt latest question) ctx.RequestAborted with
                        | Error error -> return! problem 502 (Failures.ofError "no answer" error) next ctx
                        | Ok answer ->
                            let aside =
                                settle latest.World question answer
                                |> AlreadyThere.corrected latest.Pages latest.World
                                |> onTheMap latest.Pages

                            match Store.appendAside stories id page aside with
                            | Ok() ->
                                let reply = ofAside latest.World page answer aside

                                return!
                                    json
                                        { reply with
                                            Question = asked
                                            Answer =
                                                (parts |> List.map snd |> List.distinct) @ [ reply.Answer ]
                                                |> String.concat " " }
                                        next
                                        ctx
                            | Error error -> return! problem 500 error next ctx
                finally
                    Scribe.release scribe claim
        }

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
            let! body = textOf ctx

            if not (Store.exists stories id) then
                return! problem 404 $"no story '{id}'" next ctx
            else
                match questionOf body with
                | Error reason -> return! problem 400 reason next ctx
                | Ok(question, at) ->
                    match opened stories id with
                    | Error error -> return! problem 404 error next ctx
                    | Ok story when at.IsSome || (AlreadyThere.read story.Pages story.World question).IsSome ->
                        let said: HttpHandler =
                            fun next ctx ->
                                Pictures.drawing pictures (fun () -> whereTheyAre stories id question at next ctx)

                        return! Asking.afterPictures pictures "no answer" said next ctx
                    | Ok story ->
                        match known story question with
                        | { Rest = None; Parts = parts } ->
                            return!
                                json
                                    { Page = story.Pages.Length - 1
                                      Question = question
                                      Answer = parts |> List.map snd |> List.distinct |> String.concat " "
                                      Source = "rules"
                                      Check = None
                                      Skill = None }
                                    next
                                    ctx
                        | { Rest = Some rest; Parts = parts } ->
                            // Awaited like a page's last steps: a tear-out, a fork, an offer or a turn asked for meanwhile
                            // waits for the answer rather than be refused (#361).
                            let asked: HttpHandler =
                                fun next ctx ->
                                    Pictures.drawing pictures (fun () ->
                                        fromTheDm stories backend id question parts rest next ctx)

                            return! Asking.afterPictures pictures "no answer" asked next ctx
        }
