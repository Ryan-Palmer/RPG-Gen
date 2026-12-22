/// The story arc (#211, docs/design/story-arc.md): the arc writer, the reviser, the beat and safe-place questions, and
/// the lines the arc adds to the Resolver's note and the plotter's request. New prompts, unmeasured until the step 1
/// spike and the step 4 A/B. Lines are joined with "\n" in code. No example phrasings (docs/holly-lessons.md).
module RPGGen.Engine.ArcPrompts

open System
open RPGGen.Core

/// The arc writer: the DM drafting the story's shape before play and at act breaks. It writes words only; code gives
/// every key and checks every link and count (StoryArc.ofSpine, ofDetail, withRoutes) and decides when it is asked.
let arcWriter =
    [ "You are the dungeon master of an illustrated D&D storybook, planning the story's shape in secret. The players never read what you write here. Write only what you are asked for under WRITE NOW."
      ""
      "Prepare situations, not plots: places, people, and what the opponents want and will do. Never decide what the party does, where they go or how they win."
      ""
      "- A beat is one concrete thing that happens or is learned, small enough to happen on one page, in one place, with the people it names. It is a situation the party can arrive at, never a deed of the party."
      "- A lead is what the party learns that points them to a beat: one sentence."
      "- A route is one clue to a beat: what the party could see, hear, find or be told, and where. It points toward the beat and never states it."
      "- A front is someone who wants something and the steps they take if nobody stops them; the last step is the outcome the party would want to prevent."
      "- The cast is the people, creatures, places and things the beats need, each with an exact name and one line saying who or what they are to the story. A party member is never in the cast."
      "- Each cast entry is one kind, by what it is and never by what it is called. Person: anyone of the world's peoples, human or not, and any band, crew or gang of them, also when they are named after a beast or a spirit. Creature: a being that is not of the world's peoples: an animal, a monster, an undead, a spirit, an object that moves by itself, a force of nature with a will. Place: somewhere to go. Thing: an object that does not act."
      ""
      "Use the cast's exact names wherever you name them. Keep to the world's tone and limits. Build on what has already happened and never contradict it." ]
    |> String.concat "\n"

let private partyLines (world: World) =
    world.Party
    |> List.choose (fun id -> World.tryCharacter id world)
    |> List.map (fun character -> $"- {character.Name}: {character.Concept}")

/// What the player asked for in the quest builder (#222), at the end of the spine's request. Its people and places are
/// put in the cast by code (StoryArc.ofSpine). Nothing with no brief, so the request is then as before.
let private askedFor (world: World) =
    match world.Brief with
    | None -> []
    | Some brief ->
        [ yield ""
          yield "WHAT THE PLAYERS ASKED FOR (build the story on it):"
          yield $"- The idea: {brief.Premise}"
          yield
              $"- The main quest: {brief.MainQuest} The Throughline keeps this quest, and the Ending asks whether it is done."
          yield
              "- Already in the cast, so do not list them under Cast again. Give each a part in the story, and use these exact names in Present, Owner and Needs:"
          yield! brief.People |> List.map (fun person -> $"  - {person.Name} (person): {person.Nature}")
          yield!
              brief.Places
              |> List.map (fun place ->
                  let safety = if place.Safe then "a safe place" else "a dangerous place"
                  $"  - {place.Name} ({safety}): {place.About}") ]

/// Call 1, the spine, before the opening page (or after the first turn page of a story with no arc): the story
/// starts at `start`, in the world as it is. `pages`: the story so far (only the opening page, or none).
let spineUser (world: World) (pages: Page list) (start: Location) =
    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "THE PARTY (never in the cast):"
          yield! partyLines world
          yield ""
          yield "WRITE NOW: the whole story's shape, in three acts."
          yield "- Throughline: one sentence saying what the story is about."
          yield "- Ending: one yes-or-no question that the whole story answers."
          yield
              "- Cast: the people, creatures, places and things the opening and the three acts need. Name: an exact name. Role: one line. Kind: Person, Creature, Place or Thing. Wants: a person's or creature's aim in one sentence, else empty. Safety: Safe for a place where the party can rest, talk and trade without danger (a town, an inn, a camp), else Dangerous."
          yield
              $"- Opening: the story starts at {start.Name}. Situation: one or two sentences saying what is already happening there as the book opens, in front of the party: someone in trouble, a threat arriving, a quarrel, a theft or a discovery under way. Weather, scenery and quiet study are not a situation. Present: the cast names of the people and creatures there."
          yield
              "- Acts: three, each building on the one before. Question: what the act is about, as a question. Front: Name (a few words), Owner (a person's or creature's cast name, or nobody for a danger that is no one's plan), Wants (one sentence), Steps (three to five, one sentence each, the outcome last), Pace (Fast, Steady or Slow). TurningPoint: What (the act's key event, one page-sized sentence: one thing that happens in one place, never what the party does, decides or chooses), Lead (what points the party there), Needs (the cast names it needs)."
          yield
              "The last act's turning point is the event that settles the ending question: something that happens, which the party can be there for; never a choice or deed of the party. Tie at least one act to a party member's concept. Every name in Present, Owner and Needs is the exact name of an entry in your Cast: put anyone and anything you name there in the Cast."
          yield! askedFor world ]

/// What a sequel's spine request has more than another's (#223, docs/design/sequel-books.md §5), at its end. The first
/// book's story is in the world's lore already.
let sequelSpine (sequel: Sequel.Sequel) =
    let dead =
        sequel.World.Characters.Values
        |> Seq.filter (fun character -> character.Life = Dead && not (character.Tags.Contains "hidden"))
        |> Seq.map _.Name
        |> Seq.toList

    String.concat
        "\n"
        [ yield ""
          yield ""
          yield
              "THIS IS A NEW BOOK about the same party in the same world, about a week after the earlier book ended. The earlier book is finished, its last scene is over and its danger is dealt with:"
          yield $"- It was about this: {sequel.Throughline}"
          yield $"- It settled this question: {sequel.Ending}"
          if not dead.IsEmpty then
              yield $"""- Dead, and never cast: {String.Join(", ", dead)}"""
          yield
              "Write a new story: another threat with another cause, and an ending question about something else. It may grow out of what the earlier book left behind, but never tells it again in other words, and its opening situation is a new one, not that last scene going on. People and places of the earlier book may be in the cast again, by their exact names." ]

let private castLines (arc: Arc) =
    arc.Cast
    |> List.map (fun entry ->
        let kind =
            match entry.Kind with
            | CastPerson -> "person"
            | CastCreature -> "creature"
            | CastPlace -> "place"
            | CastThing -> "thing"

        let met = if entry.Bound.IsSome then ", met" else ""
        let wants = entry.Wants |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""
        $"- {entry.Name} ({kind}{met}): {entry.Role}{wants}")

let private actLine (arc: Arc) (act: Act) =
    let turn =
        StoryArc.turnOf act.Number arc
        |> Option.map (fun beat -> $" Turning point: {beat.What}")
        |> Option.defaultValue ""

    let state =
        match act.Began, act.Ended with
        | _, Some page -> $" (ended on page {page})"
        | Some page, None -> $" (in play since page {page})"
        | None, None -> " (to come)"

    let wanting = if act.Front.Wants = "" then "" else $", wanting {act.Front.Wants}"
    $"- Act {act.Number}{state}: {act.Question} Front: {act.Front.Name}{wanting}.{turn}"

let private beatLine (beat: Beat) =
    let state =
        match beat.Reached, beat.Lost with
        | Some page, _ -> $" (happened on page {page})"
        | _, Some page -> $" (lost on page {page})"
        | None, None -> ""

    let turn = if beat.Turn then " [turning point]" else ""
    $"- [{StoryArc.beatKey beat.Key}] act {beat.Act}{turn}: {beat.What}{state}"

/// The arc so far, for the arc writer and the reviser.
let arcText (arc: Arc) =
    String.concat
        "\n"
        [ yield $"THROUGHLINE: {arc.Throughline}"
          yield $"ENDING QUESTION: {arc.Ending}"
          yield "ACTS:"
          yield! arc.Acts |> List.map (actLine arc)
          yield "BEATS:"
          yield! arc.Beats |> List.map beatLine
          yield "CAST:"
          yield! castLines arc ]

let private countWord (count: int) =
    match count with
    | 2 -> "two"
    | 3 -> "three"
    | 5 -> "five"
    | other -> string other

/// Call 2, one act's node beats, with the story so far and the arc's fixed parts in view.
let detailUser (world: World) (pages: Page list) (arc: Arc) (act: Act) =
    let turn = StoryArc.turnOf act.Number arc |> Option.map _.What |> Option.defaultValue "(none yet)"

    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "THE PARTY (never in the cast):"
          yield! partyLines world
          yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield ""
          yield $"WRITE NOW: act {act.Number} in detail. Its question: {act.Question} Its turning point: {turn}"
          yield
              $"- Beats: {countWord (StoryArc.nodesOf world)} node beats, different from each other, each a way toward the turning point that does not need the others. What: one page-sized sentence saying what happens or what is there, in one place; never what the party does, finds, discovers or decides. Lead: what points the party there. Needs: the cast names it needs (a person, a creature, a place, a thing)."
          yield
              "- Cast: only new people, creatures, places and things the beats need that the cast does not hold yet (Name, Role, Kind, Wants, Safety as before); an empty list if none." ]

/// Call 3, routes: three for each of these beats, each sited on a cast name or anywhere.
let routesUser (world: World) (pages: Page list) (arc: Arc) (beats: Beat list) =
    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield ""
          yield "WRITE NOW: three routes for each of these beats:"
          yield! beats |> List.map (fun beat -> $"- [{StoryArc.beatKey beat.Key}] {beat.What} (lead: {beat.Lead})")
          yield
              "Each route: Text, one sentence saying what the party could see, hear, find or be told that points toward the beat without stating it; Via, the cast name where the clue is, or anywhere for a rumour, a letter or a sign that can reach the party wherever they are. Put the three routes of a beat in different places, at least one of them anywhere or where the party already is." ]

/// The obstacle call (#275, docs/design/set-pieces.md section 12), after an act's routes: a set piece at one of `beats`.
let obstacleUser (world: World) (pages: Page list) (arc: Arc) (beats: Beat list) =
    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "THE PARTY (never in the cast):"
          yield! partyLines world
          yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield ""
          yield
              "WRITE NOW: one obstacle that bars the way to one of these beats, at the beat's place. The party opens it by working out how it behaves and acting on that, in any way that would really work:"

          for beat in beats do
              let place = StoryArc.obstaclePlace arc beat |> Option.map _.Name |> Option.defaultValue ""
              yield $"- [{StoryArc.beatKey beat.Key}] at {place}: {beat.What}"

          yield
              "- Situation: one to three sentences, at most 60 words: everything about the obstacle that the party can see, its guards included. It never says how to open it."
          yield
              "- Parts: two different things there, which together open the way. Each is changed by something done to it, by whoever does it and in more than one way, never by a right word, a password or the answer to a riddle. Now: how that thing is while the way is shut, as a plain statement without a full stop. Open: how the same thing is once the party has changed it, as a plain statement without a full stop, with no condition in it and never what somebody does. Note: how that thing works, what it reacts to and what does nothing to it, in at most 60 words, so that a judge can tell whether an unexpected idea would work. Lesson: one sentence on how the thing behaves, which helps the party and does not say what to do. Clues: two or three things to see or hear at that place that point to the lesson."
          yield
              "- Teamwork: AtOnce when both conditions must be true at the same moment, by two people; otherwise Apart."
          yield
              "- Alarm: three or four steps, one sentence each: what the obstacle and its guards do after each failed attempt, growing worse. In the last one the guards attack."
          yield
              "- Guards: one or two who stand there, calm until the last step. Name: a new name or title of their own that nobody in the story has. Who: one line. GuardBlock: the creature whose strength they have." ]

let unchangedRule =
    "You check an obstacle for a D&D storybook game before it is played. You read how one thing is while the way is shut and how it is said to be afterwards, and say whether anything about it has changed."

/// Is a drafted part's `Open` still the shut state? Code cannot tell it from the words.
let unchangedQuestion (part: ArcDraft.ObstaclePart) (order: string list) =
    let options =
        Map
            [ "YES", "it is as it was: still shut, stuck, locked, blocking or unmoved"
              "NO", "something about it has changed" ]

    String.concat
        "\n"
        [ yield $"While the way is shut: {part.Now}"
          yield $"Afterwards: {part.Open}"
          yield "Is the thing afterwards still as it was?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

let private causeText (cause: Revision) (arc: Arc) =
    match cause with
    | BeatLost key ->
        let what = StoryArc.tryBeat key arc |> Option.map _.What |> Option.defaultValue (StoryArc.beatKey key)

        $"A beat can no longer happen as written, because someone or something it needs is dead or destroyed: [{StoryArc.beatKey key}] {what}. Let the story reach its point another way: give the beat to someone else (Recasts), reword it, or, if it was the turning point, make a node beat of its act the turning point (Turns)."
    | FrontStopped number ->
        $"The owner of act {number}'s front is dead. Someone may take the plan on (Owners), or the act goes on without a front."
    | FrontFilled number ->
        $"Act {number}'s front has reached its outcome. Reword the act's turning point so that it fits the situation the outcome made (Rewords)."
    | Drift pages ->
        $"The party has gone {pages} pages without coming nearer the story. Add a route to the beat the story leans toward, sited on someone or something with the party now (Routes)."
    | ActBreak number ->
        $"Act {number} has just ended. Adjust the acts to come to fit what happened: reword their beats, move or add beats, change who owns a front, and if the story has truly changed course, reword the throughline and the ending question."

/// The reviser's request (§8): the trigger, the arc's future, what is already true, the story so far.
let reviseUser (world: World) (pages: Page list) (arc: Arc) (cause: Revision) =
    let fixedLines =
        [ yield! arc.Beats |> List.filter _.Reached.IsSome |> List.map (fun beat -> $"- {beat.What}")
          yield!
              arc.Cast
              |> List.filter _.Bound.IsSome
              |> List.map (fun entry -> $"- {entry.Name} [{StoryArc.castKey entry.Key}] has been met: {entry.Role}")
          yield!
              world.Notebook.Secrets
              |> List.filter Notebook.earned
              |> List.map (fun secret -> $"- {secret.Truth}") ]

    let keyed = arc.Cast |> List.map (fun entry -> $"- [{StoryArc.castKey entry.Key}] {entry.Name}")

    String.concat
        "\n"
        [ yield (Slice.stateSlice world pages).TrimEnd()
          yield ""
          yield "THE STORY'S SHAPE:"
          yield arcText arc
          yield "CAST KEYS:"
          yield! keyed
          yield ""
          yield "ALREADY TRUE (never contradict it):"
          yield! (if fixedLines.IsEmpty then [ "- nothing yet" ] else fixedLines)
          yield ""
          yield $"WHY: {causeText cause arc}"
          yield
              "WRITE NOW: as few edits as will do, often one; leave every other list empty. Refer to beats and cast by their keys, and to people, places and things in the world by their ids." ]

// ---------- The draft's checks (#211 step 1, Ryan 17 Dec: "Add beat checks") ----------
// Three narrow yes/no questions on what the arc writer drafted; a part that fails is redrafted once with the failed
// question named (ArcStep). Read from odds in both option orders, as the other side questions.

let private yesNo (fact: string) (question: string) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]

    String.concat
        "\n"
        [ yield fact
          yield question
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

let checkRule =
    "You help plan a D&D storybook game. Judge only the words given, strictly by the question."

/// A beat is one thing that happens in one place, small enough for one page.
let onePlaceQuestion (what: string) =
    yesNo
        $"Planned event: {what}"
        "Is this one thing that happens in one place, small enough to show on one page?"
        "one thing, in one place"
        "several things, or spread over several places"

/// A beat is a situation in the world, not something the party does, finds or decides.
let situationQuestion (what: string) =
    yesNo
        $"Planned event: {what}"
        "Is this a situation in the world, rather than something the party does, finds, discovers or decides?"
        "a situation in the world"
        "something the party does, finds, discovers or decides"

/// The opening's situation is already under way in front of the party.
let underWayQuestion (situation: string) =
    yesNo
        $"Opening situation: {situation}"
        "Is something already under way here, in front of the party, more than weather, scenery or quiet study?"
        "something is already happening"
        "only weather, scenery or quiet study"

/// The words the redraft is told for each failed check.
let onePlaceFailed =
    "it is not one thing in one place: make it one event, in one place, small enough for one page"

let situationFailed =
    "it says what the party does, finds, discovers or decides: write what happens in the world, or what is there"

let underWayFailed =
    "nothing is already under way: write something happening in front of the party (someone in trouble, a threat arriving, a quarrel, a theft)"

// ---------- Side questions ----------

/// The beat question (§7): did the page show the beat happening? Asked only about the beat whose "next turn" line
/// was in the page's note. YES in both orders at the threshold (StoryArc.beatThreshold).
/// Step 3 wording round (18 Dec, tune half only): the first wording accepted pages that showed part of the event or
/// something like it (a crate but not what was in it, the right thing in the wrong place).
let beatRule =
    "You help run a D&D storybook game. An event has happened only when the story plainly shows all of it happening as written: the same thing, in the same place. Part of it, something like it, a sign of it, plans, hints or talk about it are not enough."

let beatQuestion (beat: Beat) (input: string) (told: string) (order: string list) =
    let options =
        Map
            [ "YES", "what happened plainly shows all of this event, as written"
              "NO", "only part of it, something like it, or not yet" ]

    String.concat
        "\n"
        [ yield $"Event: {beat.What}"
          yield $"The player wrote: {input}"
          yield $"What happened: {told}"
          yield "Did this page show this event happening?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The safe-place question (§7), once for each new place.
let safeRule =
    "You help run a D&D storybook game. A place is safe only when people can stop there without danger: rest, talk and trade. A place with enemies, wild beasts, traps or a threat close by is not safe."

let safeQuestion (place: Location) (order: string list) =
    let options =
        Map
            [ "YES", "a safe place to stop, such as a town, an inn or a camp"
              "NO", "not a safe place to stop" ]

    String.concat
        "\n"
        [ yield $"Place: {place.Name}. {place.Description}"
          yield
              "Is this a safe place to stop, where the party can rest, talk and trade without danger, such as a town, an inn or a camp?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]

/// The opening page's brief (§6): the arc's situation, after the Narrator's usual opening request. Empty with no arc,
/// so the request is then as before.
let openingBrief (world: World) =
    match world.Arc with
    | Some arc when arc.Opening.Situation <> "" ->
        $"\nThis is already happening as the book opens: show it under way on this page, the people here in the middle of it, and the party arriving into it: {arc.Opening.Situation}"
    | _ -> ""

/// The Narrator's opening request in a sequel (#223), after the usual one.
let sequelOpening (sequel: Sequel.Sequel) =
    String.concat
        " "
        [ yield
              "\nThis page opens a new book about a party the reader knows from the earlier book. A week has passed since that book's last scene: that scene is over, its fights and dangers are past, its wounds have healed, and nobody is still where it left them or doing what they did in it. The party is rested and on its feet."
          if not sequel.Fallen.IsEmpty then
              yield
                  $"""{String.Join(" and ", sequel.Fallen)} died in the earlier book and lies buried: say so plainly in a few words, and show no body."""
          yield "Begin the new story; recall the earlier one in a sentence at most." ]

// ---------- What the arc adds to the Resolver's note and the plotter's request (§6, §7) ----------

/// The arc's lines in the Resolver's note on a turn page (`world`: before the page): the cast the story may bring in,
/// the story's next turn when its cast is here, and the closing page. Never the throughline, the ending's later acts
/// or an unearned beat; the closing line asks the page to answer the ending question.
let noteLines (world: World) =
    match world.Arc with
    | None -> []
    | Some arc when arc.Closed.IsSome -> []
    | Some arc ->
        if StoryArc.closing world then
            [ $"THE STORY ENDS ON THIS PAGE: whatever the party does, let this page bring the story to its close, answering this question: {arc.Ending}" ]
        else
            // The place may be on offer for another beat that needs it too, so the obstacle's own beat need not be the aim.
            let barred =
                StoryArc.current arc
                |> Option.map (fun act -> StoryArc.beatsOf act.Number arc)
                |> Option.defaultValue []
                |> List.tryFind (fun beat -> StoryArc.waiting beat && StoryArc.shut beat)
                |> Option.bind (fun beat ->
                    match beat.SetPiece, StoryArc.obstaclePlace arc beat with
                    | Some piece, Some place ->
                        Some(place.Key, $" What bars the way there, in plain sight: {piece.Situation}")
                    | _ -> None)

            let bars (entry: CastEntry) =
                barred
                |> Option.filter (fun (place, _) -> place = entry.Key)
                |> Option.map snd
                |> Option.defaultValue ""

            let lead = StoryArc.leadTo world |> Option.map snd

            [ yield!
                  StoryArc.due world
                  |> List.filter (fun entry -> lead |> Option.forall (fun place -> place.Key <> entry.Key))
                  |> List.map (fun entry ->
                      $"IF THE ACTION ALLOWS, THE STORY MAY BRING IN (use this exact name): {entry.Name}, {entry.Role}{bars entry}")
              match lead with
              | Some place ->
                  yield
                      $"THE STORY LEADS ON, if the party's action allows it: this page brings them to {place.Name} (use this exact name), {place.Role}.{bars place}"
              | None -> ()
              match StoryArc.nextTurn world with
              | Some beat -> yield $"THE STORY'S NEXT TURN, if the party's action allows it here: {beat.What}"
              | None -> () ]

let private pressureWords (pressure: StoryArc.Pressure) =
    match pressure with
    | StoryArc.Low -> "the front far from its end"
    | StoryArc.Rising -> "the front rising"
    | StoryArc.Close -> "the front close to its end"

/// The arc's lines in the plotter's request (§7): the act's question with the tension level, the aim, the callback.
let plotLines (world: World) (pages: Page list) =
    match world.Arc, StoryArc.tension world with
    | Some arc, Some tension ->
        let act = StoryArc.tryAct tension.Act arc
        let cast = StoryArc.serving world |> Option.map _.Cast |> Option.defaultValue []

        let place = if tension.Safe then "a safe place" else "a place of danger"

        let front =
            tension.Front
            |> Option.map (fun pressure -> ", " + pressureWords pressure)
            |> Option.defaultValue ""

        [ yield ""
          yield "THE STORY'S DIRECTION (yours alone):"
          match act with
          | Some act -> yield $"- Act {tension.Act} of {tension.Of}: {act.Question} The party is in {place}{front}."
          | None -> ()
          match StoryArc.aim world with
          | Some beat ->
              yield $"- The story leans toward: {beat.What}"

              // Once its lead is known, where it waits when the party is elsewhere (smoke run, 17 Dec: nothing led the
              // party to a needed place).
              if beat.Opened.IsSome then
                  for key in beat.Needs do
                      match cast |> List.tryFind (fun entry -> entry.Key = key) with
                      | Some entry when
                          entry.Kind = CastPlace && entry.Bound.IsSome && not (StoryArc.present world entry)
                          ->
                          yield $"- It waits at {entry.Name}: let the scene give the party a reason to go there."
                      | _ -> ()
          | None -> ()
          match StoryArc.callback pages with
          | Some(name, line) -> yield $"- Bring back: {name}, {line}"
          | None -> ()
          if tension.Safe then
              yield
                  "- The party is somewhere safe: the scene is a calm one (rest, talk, trade, a meeting), with no push to leave."
          else
              yield "- Let the scene move toward the story's direction or the act's question." ]
    | _ -> []
