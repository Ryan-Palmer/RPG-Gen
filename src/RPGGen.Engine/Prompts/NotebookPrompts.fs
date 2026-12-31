/// The DM's notebook: the plotter, its request, the plot step's side questions and the Resolver's note.
module RPGGen.Engine.NotebookPrompts

open System
open System.Text
open RPGGen.Core

// ---------- The DM's notebook (#30, docs/design/dm-notebook.md) ----------
// New prompts, unmeasured until the A/B in the design's eval plan. Their lines are joined with "\n" in code, so the
// text does not depend on the source file's line endings. No example phrasings (docs/holly-lessons.md).

/// The plotter: the DM planning between pages. It writes only words (secrets and their clues, who wants what, the
/// scene's question); code decides what is needed, checks the drafts (Notebook.merge) and moves everything after.
/// It reads the whole state and its own notebook: nothing it writes is shown to the players.
let plotter =
    [ "You are the dungeon master of an illustrated D&D storybook, planning in secret between pages. The players never read what you write here. You are given the state of the world, the story so far and your notebook. Write what you are asked for under WRITE NOW."
      ""
      "A plan sets pressure and direction. It never decides what the party does or how things end."
      ""
      "- A secret is a truth about this world that the players do not know yet and that would change what they do. Truth: one plain sentence. Clues: two or three different ways to learn of it. A clue is one sentence saying what the party would see, hear, find or be told; it points toward the truth and never states it. Where: the place, person or thing in the state that holds the clue (AtPlace, WithPerson or OnThing, by id), or Anywhere with how it reaches the party. Put the clues of one secret in different spots, at least one of them where the party is now or will soon be. Never on a party member."
      "- An aim is what someone in this world is after while the party does other things, or a danger that hangs over this place. Name: a few words. Owner: the id of the non-player whose aim it is, or nobody for a danger that is no one's plan. Wants: what the owner is after, in one sentence."
      "- The scene is what the party is in the middle of right now, in the place where they are: one question about the next few minutes of the story, ending in a question mark. It is not the quest and not the whole adventure: whatever the party does, it has its answer within three or four pages. Endings: two to four different ways it could be settled, a few words each, at least one of them bad for the party."
      ""
      "Use only people, places and things that are in the state, by the ids in [brackets]. Build on what has already happened and never contradict it. Keep to the world's tone and limits. Do not repeat anything already in your notebook." ]
    |> String.concat "\n"

let private siteWords (world: World) (site: ClueSite) =
    match site with
    | AtPlace place ->
        let placeName =
            world.Locations.TryFind place |> Option.map _.Name |> Option.defaultValue (Id.location place)

        $"at {placeName}"
    | WithPerson person -> $"with {Slice.name world person}"
    | OnThing thing ->
        let thingName = world.Items.TryFind thing |> Option.map _.Name |> Option.defaultValue (Id.item thing)
        $"on {thingName}"
    | Anywhere how -> if String.IsNullOrWhiteSpace how then "anywhere" else $"anywhere: {how}"

/// The notebook for the plotter, the hidden parts included: what it must build on and not repeat. What is in play is
/// whole (the secrets not yet earned with their clues, the aims that still stand); what is finished is one
/// line each, the newest `Notebook.pastShown` only (#164), so the text does not grow with the story.
let notebookText (world: World) =
    let notebook = world.Notebook

    let pastSecret (secret: Secret) =
        match secret.EarnedOn with
        | Some page -> $"- {secret.Truth} (known to the party since page {page})"
        | None -> $"- {secret.Truth}"

    let openSecret (secret: Secret) =
        $"- {secret.Truth} (not yet known)"
        :: [ for clue in secret.Clues ->
                 let found =
                     match clue.FoundOn with
                     | Some page -> $", found on page {page}"
                     | None -> ""

                 $"  clue: {clue.Text} ({siteWords world clue.Site}{found})" ]

    let owner (clock: ProgressClock) =
        clock.Owner |> Option.map (fun owner -> $", {Slice.name world owner}'s") |> Option.defaultValue ""

    let pastClock (clock: ProgressClock) =
        match clock.Stopped, List.tryLast clock.Steps with
        | false, Some outcome -> $"- {clock.Name}{owner clock} (done: {outcome})"
        | _ -> $"- {clock.Name}{owner clock} (stopped)"

    // The steps of an older story's clock are left out: they will not come (#339).
    let runningClock (clock: ProgressClock) = $"- {clock.Name}{owner clock}"

    let section title (lines: string list) = if lines.IsEmpty then [] else title :: lines

    let overLine =
        match Notebook.overSecrets (World.overLeads world) notebook |> List.map _.Truth with
        | [] -> []
        | over -> [ $"""- Over, never to be written again: {String.concat " | " over}""" ]

    let lines =
        [ yield!
              section
                  "SECRETS:"
                  ((Notebook.pastSecrets notebook |> List.map pastSecret)
                   @ (Notebook.openSecrets (World.parked world) notebook |> List.collect openSecret)
                   @ overLine)
          yield!
              section
                  "AIMS AND DANGERS:"
                  ((Notebook.pastClocks notebook |> List.map pastClock)
                   @ (Notebook.runningClocks notebook |> List.map (snd >> runningClock)))
          yield!
              section
                  "WHAT PEOPLE WANT:"
                  [ for KeyValue(who, wants) in notebook.Agendas -> $"- {Slice.name world who}: {wants}" ]
          match notebook.Scene with
          | Some scene ->
              let endings =
                  if scene.Endings.IsEmpty then "" else " It can end: " + String.concat "; " scene.Endings + "."

              yield $"SCENE: {scene.Question}{endings}"
          | None -> () ]

    if lines.IsEmpty then "(empty)" else String.concat "\n" lines

/// What is going on at a job's place (#334): the people and what each wants, what is so and what gives it away.
let private jobPlaceFacts (world: World) (place: JobPlace) =
    [ for who, wants in place.Wants do
          if World.tryCharacter who world |> Option.exists (fun person -> person.Life <> Dead) then
              $"- {Slice.name world who} [{Id.character who}] wants this: {wants}"
      $"- What is so, and the party may not know yet: {place.Really}"
      $"- What gives it away: {place.Shown}" ]

/// The lines of the job places that the next page may be about, for the Resolver.
let private jobPlaceLines (world: World) =
    World.jobPlacesNear world
    |> List.collect (fun place ->
        let where =
            if place.At = world.PartyLocation then
                ", where the party is now:"
            else
                " (only for when the party is there, or with these people):"

        [ yield $"GOING ON AT {World.placeName world place.At}{where}"
          yield! jobPlaceFacts world place
          yield
              "The people there go after what they want, asked or not. The game itself tells the players of what gives it away, when they walk in or look: never write that it is not there, or that it means nothing. Tell what is so only when they have earned it." ])

/// A page on which the one who is against a job's goal stands in the way (`JobVisit`), after the note on who can answer.
let standsNote (person: Character) =
    $"\n\nIN THE WAY: {person.Name} [{Id.character person.Id}] steps in on this page, whoever the party speaks to and whatever they try. The Beat tells how {person.Name} gets in the way, and the Reply is theirs: what they want instead, with a reason of their own. Nobody agrees to the party's goal yet, and nobody hands over or finds what it is about. A good roll makes {person.Name} listen, or lets slip what might change their mind."

/// The same on the last such page, which the party has earned by a good roll or a yes: they learn something for it.
let standsLastNote (person: Character) =
    $"\n\nIN THE WAY: {person.Name} [{Id.character person.Id}] steps in on this page, whoever the party speaks to and whatever they try. The Beat tells how {person.Name} stops them just before the party's goal is met: nobody agrees to it yet, and nobody hands over or finds what it is about. But the party did well, and they learn something for it: in the Reply {person.Name} blurts out, plainly and in their own words, a part of what is so, as the reason why they will not have it. If {person.Name} cannot know what is so, they tell what they have seen or heard that points to it."

/// The plotter's user turn after the last of `pages`: the state slice (the DM's view), the notebook, then what code
/// wants written. `lastScene`: the question just answered, when the scene is being replaced.
let plotUser (world: World) (pages: Page list) (wanted: Notebook.Needs) (lastScene: string option) =
    let over =
        match lastScene with
        | Some question -> $" The last scene is over; its question was: {question}"
        | None -> ""

    let asks =
        [ if wanted.Secret || wanted.Clock then
              if wanted.Secret then
                  "- Secrets: one or two new secrets."
              else
                  "- Secrets: none now (an empty list)."

              if wanted.Clock then "- Aims: one new aim." else "- Aims: none now (an empty list)."
          $"- Scene: the scene the party is in now.{over}" ]

    Slice.planState world pages
    <| String.concat
        "\n"
        [ yield ""
          yield "YOUR NOTEBOOK:"
          yield notebookText world
          // The story arc's direction (#211 §7): nothing without an arc.
          yield! ArcPrompts.plotLines world pages
          for place in World.jobPlacesNear world do
              yield ""

              yield
                  $"ALREADY PLANNED FOR {World.placeName world place.At} (build on it, never against it, and write no second secret for it):"

              yield! jobPlaceFacts world place
          yield ""
          yield "WRITE NOW:"
          yield! asks ]

/// A yes/no question with what each answer means, in `order`.
let private yesNo (question: string) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]
    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)
    String.concat "\n" (question :: lines @ [ $"Answer with one word: {words}." ])

/// One side question of the plot step, read from odds like the quest check: the fact asked about, the player's words
/// and the beat of the page just written, then YES or NO in `order`.
let private pageQuestion
    (fact: string)
    (input: string)
    (beat: string)
    (question: string)
    (yes: string)
    (no: string)
    (order: string list)
    =
    $"{fact}\nThe player wrote: {input}\nWhat happened: {beat}\n" + yesNo question yes no order

/// The scene check: is the scene's question settled by the page? Asked after each turn page while a scene is open.
/// Three rewordings were tried on 12 Dec and all lost to this one on 71 real scene pages
/// (spikes/phase6/notebook_scene_odds_20261212.txt): this wording accepts 6 of 10 finished scenes and 0 of 44
/// unfinished ones; "Is this scene over now?" with the endings shown, 1 of 10 (the model waits for the action to
/// stop); this wording with the endings shown, 3 of 10 (it looks for a listed ending); without "plainly", 2 of 8
/// unfinished tuning pages. So the scene's endings are not shown here. The scenes that never ended had story-sized
/// questions: that is the plotter's line to fix, not this one.
let sceneRule =
    "You help run a D&D storybook game. A scene's question is answered only when the story plainly settles it, one way or the other; progress, plans and hints are not an answer."

let sceneQuestion (scene: Scene) (input: string) (beat: string) (order: string list) =
    pageQuestion
        $"Scene question: {scene.Question}"
        input
        beat
        "Is the scene's question answered now?"
        "what happened plainly settles the question"
        "the question is still open"
        order

/// The clue check: did the page give the party this clue? Asked only about clues that were on offer on the page. It
/// reads the page as the player did, after the beat (#303): the Narrator tells what the Resolver wrote only as a fact
/// or lore.
let clueRule =
    "You help run a D&D storybook game. The party has a clue only when the story plainly shows them seeing, hearing, finding or being told it; a chance to find it is not enough."

let clueQuestion (clue: Clue) (input: string) (beat: string) (narration: string) (order: string list) =
    pageQuestion
        $"Clue: {clue.Text}"
        input
        (beat + "\nThe page the player read: " + narration.ReplaceLineEndings " ")
        "Did the party get this clue?"
        "what happened, or the page, plainly gives the party this clue"
        "the party does not have it yet"
        order

/// Do the player's words ask somebody here for a truth that the party has earned (#507, docs/design/earned-told.md)?
/// Asked before the rolls, and only of an earned truth. `page`: the last page; `people`: who may answer.
let askedForRule =
    "You help run a D&D 5e storybook game. The players do not know the hidden truth. They ask for it when their words put a question to somebody there, or press somebody to talk, about the very thing that the truth explains. A greeting, an order, a trade, help or a question about something else does not ask for it. Looking, searching or listening does not ask for it."

let askedForQuestion (truth: string) (people: string list) (page: string) (input: string) (order: string list) =
    let people = String.Join(", ", people)
    let page = page.ReplaceLineEndings " "

    $"The last page: {page}\n\nPeople who can answer: {people}\nHidden truth: {truth}\nThe player writes: {input}\n"
    + yesNo
        "Do the player's words ask one of these people for this truth?"
        "a full and honest answer to these words would tell this truth"
        "the words ask nobody anything, or a full and honest answer would be about something else"
        order

/// Do the player's words go for what a person hides (#444)? Asked before the dice, when nobody rolls to get an answer.
let goesForRule =
    "You help run a D&D 5e storybook game. The DM's note on a person may say that they hide something. The players have not read the note. Their words go for the hidden thing when they put a question to this person, or press them to talk, about the very matter that the hidden thing explains. A greeting, thanks, an order, a trade, a price, the way, help or a question about something else does not go for it. Looking, searching or listening does not go for it."

let goesForQuestion (name: string) (concept: string) (page: string) (input: string) (order: string list) =
    let page = page.ReplaceLineEndings " "

    $"The last page: {page}\n\nThe DM's note on {name}: {concept}\nThe player writes: {input}\n"
    + yesNo
        $"Do the player's words go for something that {name} hides?"
        $"the note says that {name} hides something, and a full and honest answer to these words would tell it"
        $"{name} hides nothing, the words are not put to {name}, or a full and honest answer would be about something else"
        order

/// The end of the Resolver's request when the player's words ask for a truth the party has earned.
let askedForNote (asked: Truths.Asked option) =
    match asked with
    | None -> ""
    | Some asked ->
        let people =
            asked.People
            |> List.map (fun person -> $"{person.Name} [{Id.character person.Id}]")
            |> String.concat " or "

        $"\n\nTHE PARTY ASKS FOR THIS NOW: {asked.Truth}\nThe party has earned it, so {people}, whomever the words are put to, tells it on this page: all of it, plainly, in their own words, in Says and in the Beat. Nothing above holds it back. Whatever else they hide, they still keep to themselves."

/// Did the line that lost its roll press this person about themself (#444)? Of the line alone: shown with the new line and
/// told that nothing was told, the model took an offer of peace for a try at the secret.
let openUpRule =
    "You help run a D&D 5e storybook game. You read one line that the player wrote to a person, and say whether it presses that person to open up about themself."

let openUpQuestion (name: string) (input: string) (order: string list) =
    $"The player wrote to {name}: {input}\n"
    + yesNo
        $"Does this line press {name} to open up about themself?"
        $"it asks after what {name} did, does, owns, wants, fears or keeps to themself, or why; or it says that something is wrong with them and wants to hear it"
        $"it asks for a thing, a favour, a price, the way or news of others; or it offers peace, threatens a fight, tells {name} to give up or leave, warns, flatters, says sorry or goodbye"
        order

/// The end of the Resolver's request when the words go for what somebody has closed for today (#444, `TruthStep.Closed`).
let closedNote (person: Character option) =
    match person with
    | None -> ""
    | Some person ->
        $"\n\nASKED AGAIN TODAY: {person.Name} [{Id.character person.Id}]. The party pressed them for this earlier today and did not get it, and their mind is made up for today, whoever asks. They do not tell it, not a part and not a hint. Says makes plain, in their own words, that they will not speak of it any more today, so that the player sees that asking on is no use now and that another day may be different. The Beat tells the same. No word of rules, dice, rolls or tries."

/// Is this only a question, and does nothing keep the one who is asked from answering it (docs/design/people-tell.md)? Asked
/// before the dice, of a roll that code may take away (`Truths.mayBePlain`). It sees what the players do not know of them.
let plainWords = [ "OPEN"; "KEEP" ]

let plainOrders = [ plainWords; List.rev plainWords ]

let plainRule =
    "You help run a D&D 5e storybook game. A hero speaks to somebody. The dice are rolled only when that person has a reason of their own to hold back what the hero asks, or when the hero does more than ask. To be frightened, hurt, sad, gruff, busy or a stranger is no reason to hold something back."

/// What this person wants, by the notes and the story's arc.
let wantsOf (world: World) (person: Character) =
    Option.toList (world.Notebook.Agendas.TryFind person.Id)
    @ (world.Arc
       |> Option.map _.Cast
       |> Option.defaultValue []
       |> List.filter (fun entry -> StoryArc.entityOf entry = Some(EntityRef.Character person.Id))
       |> List.choose _.Wants)
    |> List.distinct

/// The truths nobody has earned that name this person, or that they hold a clue to.
let hiddenOf (world: World) (person: Character) =
    world.Notebook.Secrets
    |> List.filter (fun secret ->
        not (Notebook.earned secret)
        && (secret.Truth.Contains(person.Name, StringComparison.OrdinalIgnoreCase)
            || secret.Clues |> List.exists (fun clue -> clue.Site = WithPerson person.Id)))
    |> List.map _.Truth

let plainQuestion
    (world: World)
    (person: Character)
    (page: string)
    (intent: string)
    (said: string)
    (order: string list)
    =
    let name = person.Name

    let lastPage = page.ReplaceLineEndings " "

    let options =
        Map
            [ "OPEN",
              $"the words only ask {name} to tell something, and {name} would tell it, or would say that they do not know it"
              "KEEP",
              $"{name} hides something in this matter, would harm themself or their own by telling, is against the heroes, or is paid or sworn to be silent; or the words do more than ask: they want something given, done or allowed, they threaten, trick, bargain or comfort, or the hero watches {name} for a lie" ]

    String.Join(
        "\n",
        [ $"The last page: {lastPage}"
          ""
          $"{name}: {person.Concept}"
          $"{name} towards the heroes: {person.Attitude}"
          for want in wantsOf world person do
              $"{name} wants: {want}"
          for truth in hiddenOf world person do
              $"The players do not know this, and {name} may: {truth}"
          ""
          $"The player writes: {said}"
          $"What the hero does: {intent}"
          $"Is this only a question that {name} would answer?"
          yield! QuestionPrompts.optionLines options order
          QuestionPrompts.oneWord order ]
    )

/// The end of the Resolver's request when somebody was asked such a question.
let plainNote (plain: Character list) =
    if plain.IsEmpty then
        ""
    else
        let people =
            plain
            |> List.map (fun person -> $"{person.Name} [{Id.character person.Id}]")
            |> String.concat " and "

        $"\n\nASKED A PLAIN QUESTION: {people}. Nothing keeps them from an answer, so no roll was needed. They answer what the player's words ask of them on this page, aloud: what somebody with their life would know of it, or plainly that they do not know. Says holds that answer, and the Beat tells the same. What they hide, and what the DM NOTES hold back, they still keep to themselves."

/// The end of the Resolver's request when the party asked somebody and lost the roll (docs/design/people-tell.md): the
/// player hears where that person stands, never nothing. `heldOut`: whom the party did not win over.
let heldOutNote (heldOut: Character list) =
    if heldOut.IsEmpty then
        ""
    else
        let people =
            heldOut
            |> List.map (fun person -> $"{person.Name} [{Id.character person.Id}]")
            |> String.concat ", "

        $"\n\nASKED, AND THE ROLL IS LOST: {people}. If the player's words ask them for something, they do not give it on this page, and they still answer: they understand the words and say aloud that they will not, with the reason they give for it, which need not be the true one. So the player learns where they stand in this. Says holds that answer, and the Beat tells the same."

/// The same when the lost roll was the heroes' own: what they looked for, tried to recall, or made of somebody. It decides
/// nothing about what a person who is asked says.
let ownLossNote (lost: PlannedAction list) (asked: Character list) =
    if lost.IsEmpty || asked.IsEmpty then
        ""
    else
        let acts = lost |> List.map (fun action -> $"- {action.Intent}") |> String.concat "\n"

        let people =
            asked
            |> List.map (fun person -> $"{person.Name} [{Id.character person.Id}]")
            |> String.concat " or "

        $"\n\nTHE LOST ROLL IS THE HEROES' OWN, about what they themselves find, know or make of somebody:\n{acts}\nIt does not decide what others say. If the player's words ask {people} something, they answer it aloud: what they would know of it, or plainly that they do not know, or that they will not say. Says holds that answer, and the Beat tells the same. What they hide they still keep to themselves."

/// Did the page tell a truth that waited (#507)? Asked behind the page.
let toldRule =
    "You help run a D&D 5e storybook game. The player knows only what the pages say. A page tells a hidden truth when a reader who did not know it now does: somebody says it, or the telling states it, in any words. A hint, a sign or a part of it does not tell it."

let toldQuestion (truth: string) (input: string) (narration: string) (order: string list) =
    let page = narration.ReplaceLineEndings " "

    $"Player's action: {input}\nThe page: {page}\nHidden truth: {truth}\n"
    + yesNo
        "Does the page tell the reader this truth?"
        "the page itself says it plainly, in these words or others"
        "the page does not say it, or only hints at it or gives a part"
        order

// ---------- Dangers (#286, docs/design/dangers.md): the plot step's questions about one ----------

/// Was the page a warning? Asked of the page's own text, so it is about what the player read.
let threatRule =
    "You help run a D&D storybook game. A creature or person threatens the party only when the page plainly shows them as an enemy facing the party or closing in on it. One who is far off, busy with something else, hiding, fleeing, only heard, or only wary or rude does not threaten them."

let threatQuestion (name: string) (concept: string) (narration: string) (order: string list) =
    $"Page: {narration}\nCharacter: {name} ({concept})\n"
    + yesNo
        $"Does this page show {name} threatening the party?"
        $"the page plainly shows {name} as an enemy facing the party or closing in, who may attack soon"
        $"{name} is not on the page, or does not threaten the party there"
        order

/// Is it an enemy at all? The hostile check's rule and options (QuestionPrompts.hostileQuestion), for one the world
/// has long had as Hostile.
let enemyQuestion (name: string) (concept: string) (beat: string) (order: string list) =
    $"Scene: {beat}\nCharacter: {name} ({concept})\n"
    + yesNo
        $"Is {name} an enemy of the party?"
        (QuestionPrompts.enemyMeans name)
        (QuestionPrompts.noEnemyMeans name)
        order

/// Did the party deal with it? Only a sure NO lets it strike (Dangers.unanswered).
let answerRule =
    "You help run a D&D storybook game. The party has dealt with a danger when what happened leaves the foe unable or unwilling to attack them now: they got away, hid, blocked it, trapped it, calmed it, paid it, talked it down or drove it off. An act that plainly failed, a boast, or doing something else is not enough."

let answerQuestion (name: string) (input: string) (beat: string) (order: string list) =
    pageQuestion
        $"Danger: {name} threatens the party and is about to attack."
        input
        beat
        "Has the party dealt with this danger for now?"
        $"what happened stops {name} from attacking them now"
        $"nothing that happened stops {name}"
        order

/// The danger's line in the Resolver's note (#286): the page the player answers on, and the page that ends with the
/// attack (`strikes`, Dangers.strikes: code starts that fight as the page closes).
let private dangerLines (world: World) (pages: Page list) (strikes: bool) =
    match Dangers.live pages world with
    | None -> []
    | Some danger ->
        let foe = $"{Slice.name world danger.Foe} [{Id.character danger.Foe}]"

        // Somebody who can speak says what they want (#492), so that the party can answer in words.
        let speaks = world.Characters.TryFind danger.Foe |> Option.exists (fun foe -> Srd.talks foe.StatBlock)

        if strikes then
            let ways, obeyed =
                if speaks then
                    "they got away, won it over, or did what it asked",
                    " Doing what they asked stops them, even if a roll failed."
                else
                    "they got away, or won it over", ""

            [ $"DANGER: {foe} attacks as this page ends. First let the party's action happen, then end the beat with {foe} coming at them. No blow lands and nobody is hurt on this page: the fight is played from the next page. If what the party did truly stops {foe} ({ways}), say so instead, with the op that shows it.{obeyed}" ]
        else
            let asks =
                if speaks then
                    " In the beat they say aloud what they want from the party, and the reason: something the party can do or refuse."
                else
                    ""

            [ $"DANGER: {foe} is about to attack the party. Show it in the beat, close and ready.{asks} No blow lands on this page: this is the party's moment to answer. If what they do works against {foe}, let it work, and say so plainly." ]

/// The Resolver's note from the DM's notebook, appended after its request on a turn page (never in a fight, never in
/// the state slice, which the Interpreter and Narrator also read). `world` and `pages`: before the page being written.
/// Code decides every line: the scene and whether it has run long, the clues on offer (Notebook.cluesOnOffer: one for
/// each open secret, its site present, none on the page after a find), the truths
/// already earned (an unearned truth is in no prompt but the plotter's, so the Resolver cannot tell it), what the
/// people present want, and what the step after the last page left pending. Empty with an empty notebook: the request
/// is then byte-identical. `strikes`: the page ends with a danger's attack (#286). `foundNothing`: a look failed and the
/// party won nothing (#382, `Denials.foundNothing`), so the clues on offer are left out of this page's note. `wayTold`: code
/// tells the way to an event on this page (#469), so no other clue is offered.
let notebookNote (world: World) (pages: Page list) (strikes: bool) (foundNothing: bool) (wayTold: bool) =
    let notebook = world.Notebook
    let number = pages.Length

    // On the book's last page (#569) only what the party has earned; `ArcPrompts.lastPageNote` says the rest.
    let isLast = StoryArc.mayClose world world

    // The story arc's lines (#211 §6, §7): none without an arc, so the request is then as before.
    let arcLines = if isLast then [] else ArcPrompts.noteLines world number

    let jobLines = jobPlaceLines world

    if world.Combat.IsSome || (Notebook.isEmpty notebook && arcLines.IsEmpty && jobLines.IsEmpty) then
        ""
    else
        let sceneLines =
            match notebook.Scene with
            | None -> []
            | Some scene ->
                let endings =
                    if scene.Endings.IsEmpty then "" else " It can end: " + String.concat "; " scene.Endings + "."

                let age = Notebook.sceneAge pages scene

                [ yield $"SCENE QUESTION: {scene.Question}{endings}"
                  if age >= Notebook.sceneLong then
                      yield
                          $"This scene has run {age} pages. Let this page bring it to one of its endings, or change the situation so that it must end soon." ]

        let pending =
            notebook.Pending
            |> List.map (fun note ->
                match note with
                | SceneOver question ->
                    $"THE LAST SCENE IS OVER ({question}) If the player's action allows, move on: let time pass or the party travel, and do not go back over it."
                | Meanwhile step ->
                    $"MEANWHILE, away from the party: {step} The party meets only its signs, and only where they could."
                | Complication(Some step) ->
                    $"COMPLICATION: the scene has stalled. This happens now, in front of the party, whatever they are doing: {step}"
                | Complication None ->
                    "COMPLICATION: the scene has stalled. Something happens now that the party must answer: a new danger, an arrival or a turn for the worse that bears on the scene question.")

        let clues =
            match Notebook.cluesOnOffer world number |> List.map snd with
            | _ when foundNothing || wayTold -> []
            | [] -> []
            | offered ->
                "CLUES THE PARTY CAN FIND HERE (give one only when the action earns it: a search, a question, a success; on a failed roll a clue can still come, at a cost. When you give one, say plainly in the beat what the party learns):"
                :: [ for clue in offered -> $"- {clue.Text} ({siteWords world clue.Site})" ]

        let earned =
            match Notebook.waiting world with
            | _ when wayTold -> []
            | [] -> []
            | truths ->
                "THE PARTY HAS EARNED THIS (it may come out plainly now, when the action fits):"
                :: [ for truth in truths -> $"- {StoryArc.withPlace world truth}" ]

        let wants =
            match Notebook.agendasHere world with
            | [] -> []
            | agendas ->
                "WHAT THEY WANT:"
                :: [ for character, wanted in agendas -> $"- {character.Name} [{Id.character character.Id}]: {wanted}" ]

        match
            if isLast then
                earned
            else
                sceneLines
                @ pending
                @ dangerLines world pages strikes
                @ clues
                @ earned
                @ wants
                @ jobLines
                @ arcLines
        with
        | [] -> ""
        | lines ->
            "\n\nDM NOTES (your own plan, hidden from the players: use it to decide what happens, never quote it):\n"
            + String.concat "\n" lines
