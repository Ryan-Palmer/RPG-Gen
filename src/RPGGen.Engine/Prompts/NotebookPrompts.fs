/// The DM's notebook: the plotter, its request, the plot step's side questions and the Resolver's note.
module RPGGen.Engine.NotebookPrompts

open System
open System.Text
open RPGGen.Core

// ---------- The DM's notebook (#30, docs/design/dm-notebook.md) ----------
// New prompts, unmeasured until the A/B in the design's eval plan. Their lines are joined with "\n" in code, so the
// text does not depend on the source file's line endings. No example phrasings (docs/holly-lessons.md).

/// The plotter: the DM planning between pages. It writes only words (secrets and their clues, clocks and their steps,
/// the scene's question); code decides what is needed, checks the drafts (Notebook.merge) and moves everything after.
/// It reads the whole state and its own notebook: nothing it writes is shown to the players.
let plotter =
    [ "You are the dungeon master of an illustrated D&D storybook, planning in secret between pages. The players never read what you write here. You are given the state of the world, the story so far and your notebook. Write what you are asked for under WRITE NOW."
      ""
      "A plan sets pressure and direction. It never decides what the party does or how things end."
      ""
      "- A secret is a truth about this world that the players do not know yet and that would change what they do. Truth: one plain sentence. Clues: two or three different ways to learn of it. A clue is one sentence saying what the party would see, hear, find or be told; it points toward the truth and never states it. Where: the place, person or thing in the state that holds the clue (AtPlace, WithPerson or OnThing, by id), or Anywhere with how it reaches the party. Put the clues of one secret in different spots, at least one of them where the party is now or will soon be. Never on a party member."
      "- A clock is someone's plan, or a danger, that moves on by itself while the party does other things. Name: a few words. Owner: the id of the non-player whose plan it is, or nobody for a danger that is no one's plan. Wants: what the owner is after, in one sentence. Steps: three to five things that happen in order if nobody stops them, one sentence each, each leaving signs the party could later come upon; the last step is the outcome the party would want to prevent. Pace: Fast, Steady or Slow."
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
/// whole (the secrets not yet earned with their clues, the running clocks with their steps); what is finished is one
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

    let runningClock (clock: ProgressClock) =
        $"- {clock.Name}{owner clock} ({clock.Filled} of {clock.Steps.Length} steps done)"
        :: [ for index, step in List.indexed clock.Steps ->
                 let mark = if index < clock.Filled then "done" else "to come"
                 $"  {index + 1}. {step} ({mark})" ]

    let section title (lines: string list) = if lines.IsEmpty then [] else title :: lines

    let lines =
        [ yield!
              section
                  "SECRETS:"
                  ((Notebook.pastSecrets notebook |> List.map pastSecret)
                   @ (Notebook.openSecrets notebook |> List.collect openSecret))
          yield!
              section
                  "CLOCKS:"
                  ((Notebook.pastClocks notebook |> List.map pastClock)
                   @ (Notebook.runningClocks notebook |> List.collect (snd >> runningClock)))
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

              if wanted.Clock then "- Clocks: one new clock." else "- Clocks: none now (an empty list)."
          $"- Scene: the scene the party is in now.{over}" ]

    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "YOUR NOTEBOOK:"
          yield notebookText world
          // The story arc's direction (#211 §7): nothing without an arc.
          yield! ArcPrompts.plotLines world pages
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

/// The clue check: did the page give the party this clue? Asked only about clues that were on offer on the page.
let clueRule =
    "You help run a D&D storybook game. The party has a clue only when the story plainly shows them seeing, hearing, finding or being told it; a chance to find it is not enough."

let clueQuestion (clue: Clue) (input: string) (beat: string) (order: string list) =
    pageQuestion
        $"Clue: {clue.Text}"
        input
        beat
        "Did the party get this clue?"
        "what happened plainly gives the party this clue"
        "the party does not have it yet"
        order

/// The hinder check: did the party set a running clock's plan back? Asked about each running clock.
let hinderRule =
    "You help run a D&D storybook game. A plan is set back only when what the party did plainly makes it harder or slower to carry out; talk, suspicion and intentions are not enough."

let hinderQuestion (clock: ProgressClock) (input: string) (beat: string) (order: string list) =
    let next = clock.Steps |> List.tryItem clock.Filled |> Option.defaultValue ""

    pageQuestion
        $"Plan: {clock.Name}. Its next step: {next}"
        input
        beat
        "Did the party set this plan back?"
        "what the party did plainly hinders the plan"
        "the plan goes on as before"
        order

// ---------- Dangers (#286, docs/design/dangers.md): the plot step's questions about one, and who a clock brings ----------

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
        $"{name} would fight or harm the party"
        $"{name} would not fight the party, even if wary, rude or unhelpful"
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

/// Does a filled clock bring someone to fight, here? A hazard and a thing that happens elsewhere are both NO: their
/// note stays as it was.
let clockRule =
    "You help run a D&D storybook game. A plan or danger has run its whole course while the party did other things. Say whether it now brings a creature or people who come at the party themselves, where they are, and could be fought. A flood, a fire or a collapse is not someone to fight. Trouble for other people or other places does not come at the party."

let clockQuestion
    (name: string)
    (steps: string list)
    (place: string)
    (placeText: string)
    (lastPage: string)
    (order: string list)
    =
    let told = steps |> List.mapi (fun index step -> $"{index + 1}. {step}") |> String.concat "\n"

    $"{name}, all of it now happened:\n{told}\nThe party is at {place}: {placeText}\nThe last page: {lastPage}\n"
    + yesNo
        "Does this bring a creature or people to attack the party there now?"
        "a creature or people now come at the party themselves, where they are"
        "it is a hazard with nobody to fight, or it happens to others, elsewhere, or only changes the mood"
        order

/// The plotter's request for who a filled clock brings (Schema.dangerFoe).
let foeUser (world: World) (pages: Page list) (clock: ProgressClock) (known: Character list) =
    let steps = clock.Steps |> List.mapi (fun index step -> $"{index + 1}. {step}")

    let foes = known |> List.map (fun foe -> $"- {Id.character foe.Id}: {foe.Name} ({foe.Concept})")

    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield $"THIS PLAN HAS RUN ITS COURSE ({clock.Name}):"
          yield! steps
          if not foes.IsEmpty then
              yield ""
              yield "FOES THE STORY HAS:"
              yield! foes
          yield ""
          yield "WRITE NOW:"
          yield
              $"- The one foe who now comes at the party because of this. Who: the id of a foe the story has, only if this plan is plainly about them; otherwise {Schema.newFoe}. Name: what the party would call them on sight, two to four words. Look: one plain sentence on how they look. StatBlock: the closest kind of creature. One foe only: if the plan speaks of many, the one who comes ahead of the rest." ]

/// The danger's line in the Resolver's note (#286): the page that must show it, the page the player answers on, and
/// the page that ends with the attack (`strikes`, Dangers.strikes: code starts that fight as the page closes).
let private dangerLines (world: World) (pages: Page list) (strikes: bool) =
    match
        Dangers.live pages world
        |> Option.bind (fun danger -> Dangers.foeOf world danger |> Option.map (fun foe -> danger, foe))
    with
    | None -> []
    | Some(danger, foe) ->
        let foe, unmade =
            if world.Characters.ContainsKey foe.Id then
                $"{foe.Name} [{Id.character foe.Id}]", ""
            else
                match danger.Stage with
                | DangerStage.Coming(_, _, Some make) ->
                    foe.Name,
                    $" {foe.Name} ({make.Look}) is added to the world for you after this page: do not create it."
                | _ -> foe.Name, ""

        match danger.Stage with
        | DangerStage.Coming(threat, _, _) ->
            [ $"DANGER: {threat} It reaches the party on this page, whatever they are doing: {foe} comes at them. Say plainly in the beat that {foe} is here in front of them and means them harm. Nobody is hurt yet and no fight starts: the party must have time to answer.{unmade}" ]
        | DangerStage.Striking _ when strikes ->
            [ $"DANGER: {foe} attacks as this page ends. First let the party's action happen, then end the beat with {foe} coming at them. No blow lands and nobody is hurt on this page: the fight is played from the next page. If what the party did truly stops {foe} (they got away, or won it over), say so instead, with the op that shows it." ]
        | DangerStage.Warned _
        | DangerStage.Striking _ ->
            [ $"DANGER: {foe} is about to attack the party. Show it in the beat, close and ready. No blow lands on this page: this is the party's moment to answer. If what they do works against {foe}, let it work, and say so plainly." ]
        | DangerStage.Over _ -> []

/// The Resolver's note from the DM's notebook, appended after its request on a turn page (never in a fight, never in
/// the state slice, which the Interpreter and Narrator also read). `world` and `pages`: before the page being written.
/// Code decides every line: the scene and whether it has run long, the clues on offer (Notebook.cluesOnOffer: one for
/// each open secret, its site present, none on the page after a find), the truths
/// already earned (an unearned truth is in no prompt but the plotter's, so the Resolver cannot tell it), what the
/// people present want, and what the step after the last page left pending. Empty with an empty notebook: the request
/// is then byte-identical. `strikes`: the page ends with a danger's attack (#286).
let notebookNote (world: World) (pages: Page list) (strikes: bool) =
    let notebook = world.Notebook
    let number = pages.Length

    // The story arc's lines (#211 §6, §7): none without an arc, so the request is then as before.
    let arcLines = ArcPrompts.noteLines world

    if world.Combat.IsSome || (Notebook.isEmpty notebook && arcLines.IsEmpty) then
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
            match Notebook.cluesOnOffer world number with
            | [] -> []
            | offered ->
                "CLUES THE PARTY CAN FIND HERE (give one only when the action earns it: a search, a question, a success; on a failed roll a clue can still come, at a cost. When you give one, say plainly in the beat what the party learns):"
                :: [ for _, clue in offered -> $"- {clue.Text} ({siteWords world clue.Site})" ]

        let earned =
            match Notebook.recentlyEarned number notebook with
            | [] -> []
            | truths ->
                "THE PARTY HAS EARNED THIS (it may come out plainly now, when the action fits; record it with AddLore):"
                :: [ for truth in truths -> $"- {truth}" ]

        let wants =
            match Notebook.agendasHere world with
            | [] -> []
            | agendas ->
                "WHAT THEY WANT:"
                :: [ for character, wanted in agendas -> $"- {character.Name} [{Id.character character.Id}]: {wanted}" ]

        match sceneLines @ pending @ dangerLines world pages strikes @ clues @ earned @ wants @ arcLines with
        | [] -> ""
        | lines ->
            "\n\nDM NOTES (your own plan, hidden from the players: use it to decide what happens, never quote it):\n"
            + String.concat "\n" lines
