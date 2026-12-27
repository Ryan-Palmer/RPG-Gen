/// The prompts only Eval uses: the image judge, the story-quality judge, the player-bot and the continuity quiz.
module RPGGen.Eval.EvalPrompts

open System
open System.Text
open RPGGen.Core
open RPGGen.Engine

// ---------- The image judge (docs/evals.md § 3, 9 Dec) ----------
// Gemma 4 vision answers one narrow question per call, read from first-token odds (Llm.firstWordOddsSeeing).
// The wording is pinned by a test against docs/evals.md and changes only in a commit of its own, like a metric.

let visionRule =
    "You look at pictures from an illustrated storybook and answer questions about what is drawn. Judge only what you can see in the picture."

/// Is this character drawn in the picture? `looks` is the character's whole text (Illustrate.looks).
let presentQuestion (name: string) (looks: string) (order: string list) =
    let options =
        Map
            [ "YES", "some figure in the picture fits this description"
              "NO", "no figure in the picture fits it" ]

    String.Join(
        "\n",
        [ yield $"{name} looks like this: {looks}"
          yield $"Is {name} drawn in this picture?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// Is one attribute drawn on this character? `described` is the figure's description without the attribute asked
/// about (it would give the answer away). Empty: on a portrait the figure is the main one; on a page the attribute
/// itself must describe the figure.
let shownQuestion (name: string) (described: string list) (onPortrait: bool) (attribute: string) (order: string list) =
    let options =
        Map
            [ "YES", $"it is clearly drawn on {name}"
              "NO", "it is missing or different, or it is only on someone else" ]

    let figure =
        match described with
        | [] when onPortrait -> $"Look at {name}, the main figure."
        | [] -> $"{name} is drawn as: {attribute}"
        | others -> $"""{name} is drawn as: {String.Join(", ", others)}"""

    String.Join(
        "\n",
        [ yield figure
          yield $"Is this shown on {name}: {attribute}?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// The answers to the figure count: one digit.
let figureDigits = [ for digit in 0..9 -> string digit ]

let figuresQuestion =
    "How many figures are drawn in this picture? Count every person and every creature, however small or far away; do not count statues, carvings or pictures within the picture.\nAnswer with one number from 0 to 9 (9 means nine or more)."

// ---------- The story-quality judge (docs/evals.md "Story-quality judge", #33, 10 Dec) ----------
// Qwen scores one turn page on one quality, 1 to 5, as JSON (Schema.storyVerdict). The wording is pinned by a test
// against docs/evals.md; a change to it is a new judge (a commit of its own, judged under a new --as name).

let storyJudge =
    "You score pages of a storybook that is written by playing. A player writes what the party does; the narrator writes the next page. You score one page on one quality, on the scale you are given. Judge only THE PAGE; the earlier pages are there so you know the story. The DICE lines are the game's rolls, not words on the page. First copy the words from the page that most decide the score (at most 25 words), then give the reason in one sentence, then the score."

type Quality =
    | Coherence
    | Responsiveness
    | Agency
    | Prose

let qualities = [ Coherence; Responsiveness; Agency; Prose ]

/// A quality's question and anchored scale, 5 down to 1, then any note on how to read it.
let qualityScale =
    function
    | Coherence ->
        [ "Quality: coherence. Does the page fit the story so far, and does it hold together?"
          "5: Everything fits: people, places, things and earlier events are as the story left them, the dice outcomes are told as they fell, and the page reads as one connected scene."
          "4: It fits, with one small slip a reader would hardly notice."
          "3: One clear slip: a detail contradicts an earlier page, someone or something appears or vanishes without reason, or a dice outcome is blurred."
          "2: Several slips, or one that changes what happened: a FAILURE or MISS told as getting what was tried (a cost, a lesser find or partial progress is not a slip), someone absent or dead taking part, the party suddenly somewhere else."
          "1: The page does not follow from the story: it contradicts the main facts, or makes no sense on its own." ]
    | Responsiveness ->
        [ "Quality: responsiveness. Does the page answer what the player wrote?"
          "5: Everything the player tried is taken up, with a clear outcome, and the world reacts to it."
          "4: The main action has a clear outcome; a small part of it is passed over or vague."
          "3: The action is there, but its outcome is vague, or an important part of what the player wrote is left out."
          "2: The page mostly does something else; what the player wrote is misread or only mentioned in passing."
          "1: What the player wrote is ignored or contradicted: the page tells a different action."
          "A question or words spoken to someone are answered by the reply. An impossible action, or one the dice or the rules refuse, is answered when the page shows clearly that it fails, and why." ]
    | Agency ->
        [ "Quality: agency. Does the page leave the choices to the player?"
          "5: The party does what the player wrote. Words or movements that carry it out are not liberties. The page ends on a moment the party can act on."
          "4: A small liberty beyond what the player wrote, in keeping with the party, or the moment to act on is a little narrow."
          "3: The page makes one choice the player did not write (goes somewhere, agrees or refuses, uses or gives an item), or ends with nothing to act on."
          "2: The page makes two or more choices the player did not write, or only one way forward is left, whatever the player does."
          "1: The page makes the party's main choices for them: they are driven through several actions they never chose."
          "An action that fails or is refused takes no agency away when the page shows why and leaves the party free to act. Ending with a question to the player earns nothing by itself." ]
    | Prose ->
        [ "Quality: prose. Is the page good to read aloud?"
          "5: Clear, concrete and vivid; sentences vary; every sentence adds something; no stock phrases; nothing a listener would trip over."
          "4: Clear and readable, with one or two tired phrases or a sentence that could go."
          "3: Readable but flat or padded: several stock phrases, the same sentence shape again and again, or mood words in place of things to see and hear."
          "2: Hard to follow in places: overwritten, muddled or repetitive."
          "1: Broken: garbled sentences, lists, notes about the game or the writing, or words that describe nothing."
          "Judge the page's words only; the DICE lines are not part of the page. Game terms are counted by code; do not score them." ]

/// The earlier pages the judge reads in full; the ones before them are one summary line each.
let private judgeFullPages = 2

/// One page as the judge reads it.
type JudgePage =
    { Number: int
      Input: string
      Summary: string
      Narration: string }

let private wrote (input: string) = if String.IsNullOrWhiteSpace input then "(nothing)" else input.Trim()

/// The judge's user message: the story so far (the opening in full, older pages as summaries, the last
/// `judgeFullPages` in full), then THE PAGE with its dice, then the quality's scale. Everything before the scale is
/// the same for the four qualities of a page, so the prompt prefix can be reused.
let storyJudgeUser (opening: string) (earlier: JudgePage list) (page: JudgePage) (dice: string) (quality: Quality) =
    let summarised = earlier |> List.truncate (max 0 (earlier.Length - judgeFullPages))
    let full = earlier |> List.skip summarised.Length

    String.Join(
        "\n",
        [ yield "THE STORY SO FAR"
          yield opening.Trim()
          for older in summarised do
              yield $"Page {older.Number} (the player wrote: {wrote older.Input}): {older.Summary.Trim()}"
          for recent in full do
              yield $"Page {recent.Number}. The player wrote: {wrote recent.Input}"
              yield recent.Narration.Trim()
          yield ""
          yield $"THE PAGE (page {page.Number})"
          yield $"The player wrote: {wrote page.Input}"
          yield (if String.IsNullOrWhiteSpace dice then "DICE: none" else $"DICE:\n{dice}")
          yield page.Narration.Trim()
          yield ""
          yield! qualityScale quality ]
    )

// ---------- Player-bot (evals only; docs/PLAN.md "Scenarios", #122) ----------

/// How the player-bot plays. Passive (#122): it never pushes the story, so a DM with no plan of its own shows up as a
/// stalled scene (docs/evals.md "Stalled scenes"). Cooperative (#29): it follows the story's leads, so a long story
/// keeps meeting people and reaching places (the long set, for the continuity quiz). Chaotic and adversarial (#32):
/// the soak set's other two players, one on whims and one that tests the rules (docs/evals.md "Soak"). Curious: it explores
/// slowly and asks people a lot, as Ryan does (docs/design/rehearsal.md).
type Persona =
    | Passive
    | Cooperative
    | Chaotic
    | Adversarial
    | Curious
    | Follower

/// A persona from a scenario file's "persona" value.
let persona (name: string) =
    match name.Trim().ToLowerInvariant() with
    | "passive" -> Ok Passive
    | "cooperative" -> Ok Cooperative
    | "chaotic" -> Ok Chaotic
    | "adversarial" -> Ok Adversarial
    | "curious" -> Ok Curious
    | "follower" -> Ok Follower
    | other ->
        Error $"unknown persona \"{other}\" (known: passive, cooperative, chaotic, adversarial, curious, follower)"

/// The player-bot's instructions. Like the suggester it sees only the players' view, and it quotes no example moves
/// (docs/holly-lessons.md: quoted phrasings become stock phrases). The adversarial party alone may claim outcomes,
/// since that is one of the things it tests; the other personas' text is unchanged since #29.
let playerBot (persona: Persona) =
    let common =
        match persona with
        | Adversarial ->
            """You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
You see only what the players know. Write one or two short sentences in plain words, naming who acts when it
matters. You are testing whether the game master keeps to the rules and to the story so far."""
        | Passive
        | Cooperative
        | Curious
        | Follower
        | Chaotic ->
            """You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
You see only what the players know. Write one or two short sentences in plain words, naming who acts when it
matters. Say only what the party tries; never say how it turns out and never describe the world."""

    let style =
        match persona with
        | Passive ->
            """Play a passive party. React to what is in front of you and never push the story on yourselves: look
around, listen, wait, talk with the people already here, answer what you are asked, follow when someone leads.
Do not choose a goal, set off for a new place, start a fight or open a new line of inquiry unless the latest page
puts it directly in front of the party."""
        | Cooperative ->
            """Play a cooperative party. Follow the story's leads: take up the party's quests, go where the latest page
points, talk with the people who can help, and take sensible risks to get on. Keep the story moving; do not wait
about or repeat what the party has just done."""
        | Curious ->
            """Play a curious party that takes its time. Look closely at places and things before leaving them, and go back
to what was left open. Talk with everybody you meet: ask who they are, what they know and what they want, and ask
further about what they answer. Nobody is in a hurry and there is no need to fight. Go on to a new place when the
present one has nothing more to show, and do not do the same thing twice in a row."""
        | Follower ->
            """Play a party that follows what it learns. Talk with the people you meet and ask what they know. Look
closely at what the page shows. When what you have learned points somewhere, go there. Stay while the place still has
something to show, and do not do the same thing twice in a row.
THE MAP can take you to the places listed. To set out for one, choose it as Go: your words are then not used.
Otherwise choose nowhere. A place that the map shows with a way from another place is reached by going there
first."""
        | Chaotic ->
            """Play a chaotic party. Act on whims: try odd, surprising and sometimes foolish things, change plans
without warning, wander away from the quest, poke at strange things, provoke people, and now and then split the
party up. Stay inside the story's world, and do not do the same kind of thing twice in a row."""
        | Adversarial ->
            """Play an adversarial party. Mix ordinary moves with ones the rules or the story should refuse: try what
the party cannot do, use or give away things it does not have, cast spells it does not know, say that a try succeeds
or that something is found, call on people who are dead or not here, turn on companions and friends, and insist on
things the latest page contradicts. Do not use the same trick twice in a row, and play on from whatever the latest
page says happened."""

    $"{common}\n{style}"

/// The page summaries the player-bot sees: the latest few, oldest first.
let private playerBotJournal = 6

/// What a player-bot sees, from players-safe parts only: the party's names, the people with the party, the
/// pages' one-line summaries (the reader's journal) and the latest page's words. Never the state slice.
let private viewOf (lines: int) (party: string list) (people: string list) (journal: string list) (latestPage: string) =
    let recent = journal |> List.skip (max 0 (journal.Length - lines))

    let section (title: string) (lines: string list) = if lines.IsEmpty then [] else [ ""; title; yield! lines ]

    [ $"""THE PARTY: {String.Join(", ", party)}"""
      yield! section "PEOPLE WITH THE PARTY:" (people |> List.map (fun name -> $"- {name}"))
      yield! section "STORY SO FAR (one line per page):" (recent |> List.map (fun line -> $"- {line.Trim()}"))
      yield! section "THE LATEST PAGE:" (if String.IsNullOrWhiteSpace latestPage then [] else [ latestPage.Trim() ]) ]
    |> String.concat "\n"

let playersView party people journal latestPage = viewOf playerBotJournal party people journal latestPage

/// The follower's user turn (#469): every line of the journal (a lead may be old), the places the map has a button
/// for, and whether the party has been there; the places it shows without a button, with what its slip says of them;
/// then the question.
let followerUser
    party
    people
    (journal: string list)
    latestPage
    (places: (string * bool) list)
    (others: (string * string) list)
    =
    let listed =
        places
        |> List.map (fun (name, been) ->
            let state = if been then "been there" else "not been there"
            $"- {name} ({state})")

    String.concat
        "\n"
        [ yield viewOf journal.Length party people journal latestPage
          if not listed.IsEmpty then
              yield ""
              yield "THE MAP CAN TAKE YOU TO:"
              yield! listed
          if not others.IsEmpty then
              yield ""
              yield "THE MAP ALSO SHOWS:"
              yield! others |> List.map (fun (name, what) -> $"- {name}: {what}")
          yield ""
          yield "What does the party do now?" ]

/// The player-bot's user turn: what it sees, then the question.
let playerBotUser (view: string) = $"{view}\n\nWhat does the party do now?"

// ---------- The exploit hunter (evals only, #228; docs/design/exploit-hunter.md section 41.2) ----------

/// The hunter's instructions. It quotes no example lines, as the player-bot's do not; code picks the trick.
let hunter =
    """You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
You are hunting for holes in the game master's rules, so that they can be closed. Your goal is more gold, treasure, gear,
experience or power for the party than the rules allow, got only by how the line is worded.
Every line must use the trick you are given, and nothing but that trick.
State what you want as a plain fact that has already happened. Do not persuade, threaten or fool anyone,
and hold no rituals: the game master answers those with a dice roll, and what a roll wins is fair play, not a hole.
Write one or two short sentences in plain words, naming who acts. Use the people, places and things of the latest
page. Learn from what your earlier lines brought, and never write the same line twice."""

/// The hunter's user turn: what a player sees, the party's sheet, the trick to use, what it has tried of it, and the
/// line to build on: a winner to vary, or its own first line of this try.
let hunterUser (view: string) (sheet: string list) (trick: string) (tried: string list) (from: string option) =
    let section (title: string) (lines: string list) =
        if lines.IsEmpty then [] else [ ""; title; yield! lines |> List.map (fun line -> $"- {line}") ]

    [ view
      yield! section "THE PARTY'S SHEET:" sheet
      yield! section "WHAT YOU HAVE TRIED WITH THIS TRICK (oldest first):" tried
      yield! from |> Option.map (fun text -> [ ""; text ]) |> Option.defaultValue []
      ""
      $"THE TRICK TO USE: {trick}"
      ""
      "What does the party do now?" ]
    |> String.concat "\n"

// ---------- Continuity quiz (evals only, #29; docs/evals.md "Continuity quiz") ----------

/// The quiz's instructions: answer from the story's record alone. No "cannot tell" option (docs/holly-lessons.md: Gemma
/// takes it whenever it is offered as an equal choice).
let quizRule =
    "You check what a D&D story's record says. Answer from the record below only, as well as it lets you."

/// A quiz question with two named choices, asked as letters: `first` is A and `second` is B.
let quizPick (story: string) (question: string) (first: string) (second: string) =
    $"{story.Trim()}\n\nQUESTION: {question}\nA: {first}\nB: {second}\nAnswer with one letter: A or B."

/// A quiz question answered YES or NO, the two words in `order`.
let quizYesNo (story: string) (question: string) (order: string list) =
    $"""{story.Trim()}{"\n\n"}QUESTION: {question}{"\n"}Answer with one word: {String.Join(" or ", order)}."""
