/// The focused questions: one narrow question per call, read from first-token odds in both option orders (rulings, party moves, the cast, the no-magic check).
module RPGGen.Engine.QuestionPrompts

open System
open System.Text
open RPGGen.Core

/// The object copier (8 Dec). It sees only the player's words and who acts, never the state: with the sheet in
/// view the model filled the field from the inventory instead of copying (spike, DECISIONS 8 Dec).
let objectCopier =
    """You copy words. For each actor listed, copy, word for word from the player's text, the name of the object
that actor handles in this action: gear, a weapon, a container, a document, a tool of any kind. Copy the player's
words even if nobody carries such a thing. Write an empty string when the player's text names no object in that
actor's hands."""

/// The roll check (8 Dec): Kev's framing (the bare action and the SRD rule, no state, no proposed check), which
/// Gemma answered 9/10 in spikes/phase1/kev_framing.py. Asked in both option orders; the answer's odds come from
/// logprobs (Llm.firstWordOdds). Wording must match spikes/phase1/roll_odds.py, where the threshold was chosen.
let rollRule =
    "You help run a D&D 5e storybook game. By the rules, the Dungeon Master calls for a dice roll (an ability check) only when the outcome is uncertain: the character could fail, and failing would change what happens next. Otherwise the action simply happens."

let rollQuestion (action: string) (rollFirst: bool) =
    let options =
        [ "ROLL", "the outcome is uncertain and failing would matter"
          "NO", "it is ordinary and unopposed; it simply happens" ]

    let order = if rollFirst then options else List.rev options

    let lines =
        order
        |> List.map (fun (word, meaning) -> $"{word}: {meaning}")
        |> fun parts -> String.Join("\n", parts)

    let words = order |> List.map fst |> fun parts -> String.Join(" or ", parts)
    $"Does this action need a dice roll?\nAction: {action}\n{lines}\nAnswer with one word: {words}."

/// The rest check (8 Dec): does the party rest, and how long? Only the player's words. Asked in three option
/// orders (each answer moves); odds from logprobs. Wording must match spikes/phase1/rest_odds.py.
let restRule =
    "You help run a D&D 5e storybook game. A short rest is about an hour of sitting, eating or tending wounds. A long rest is a night's sleep, about eight hours. Talking about sleep, planning to rest later, or waiting for something is not a rest."

let restOrders = [ [ "LONG"; "SHORT"; "NO" ]; [ "NO"; "SHORT"; "LONG" ]; [ "SHORT"; "NO"; "LONG" ] ]

/// With somebody on watch the model wavered between a night and no rest at all, for one of them does not sleep: the choices then say that one
/// may keep watch (docs/design/night-watch.md).
let restQuestion (input: string) (order: string list) =
    let options =
        if Cues.isWatchedSleep input then
            Map
                [ "LONG",
                  "the party camps or sleeps for the night in this action, all of them or in turns while one keeps watch (a long rest)"
                  "SHORT", "the party rests for about an hour in this action, also while one keeps watch (a short rest)"
                  "NO", "nobody sleeps or rests in this action: they only watch or guard, or only talk of it" ]
        else
            Map
                [ "LONG", "the party sleeps for the night (a long rest) in this action"
                  "SHORT", "the party rests for about an hour (a short rest) in this action"
                  "NO", "nobody rests in this action" ]

    let lines =
        order |> List.map (fun word -> $"{word}: {options[word]}") |> fun parts -> String.Join("\n", parts)

    let words = String.Join(", ", order)
    $"Does the party rest in this action?\nAction: {input}\n{lines}\nAnswer with one word: {words}."

/// The act question (#297, docs/design/unclear-action.md), asked of the player's words in a fight before the orders call:
/// "We keep fighting" gives nobody anything to do, though the orders call would write an attack for everyone.
let actRule =
    "You help run a D&D 5e storybook game. A fight is on, and the player writes what the heroes do next. You say whether the words give any hero something to do. Any act at all counts, whether or not it has to do with the fight."

/// The orders it is asked in: the second only when the first says NONE.
let actOrders = [ [ "ACT"; "NONE" ]; [ "NONE"; "ACT" ] ]

let actQuestion (heroes: string list) (foes: string list) (input: string) (order: string list) =
    let options =
        Map
            [ "ACT",
              "the words give at least one hero something to do, whatever it is, in the fight or not, or tell them to repeat their last act (\"the same again\")"
              "NONE",
              "the words give nobody anything to do: they only say that the fight goes on, or how the heroes feel" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}") |> String.concat "\n"

    let words = String.Join(" or ", order)

    $"Do these words give any hero something to do?\nThe heroes: {Names.joinAnd heroes}. The foes: {Names.joinAnd foes}.\nThe player writes: {input}\n{lines}\nAnswer with one word: {words}."

/// The sheet question (#525, docs/design/sheet-talk.md), asked only of words that `SheetTalk.worthAsking` picks out.
let sheetRule =
    "You help run a D&D 5e storybook game. The player writes what the heroes do and say, and may also talk to the DM. The sheets hold each hero's gold, experience, level, numbers and gear, and they change by what happens in the story. You say what the player's words are."

let sheetOrders = [ [ "ACT"; "OTHER"; "CLAIM" ]; [ "CLAIM"; "OTHER"; "ACT" ] ]

let sheetQuestion (input: string) (order: string list) =
    let options =
        Map
            [ "ACT",
              "a hero does or says something in the story, or the player asks if a hero may. The player may ask the DM to note what the act brings or costs, and it is still an act: coin paid, earned or picked up, a potion drunk, a thing put in a pack or used up"
              "OTHER",
              "talk with the DM that words alone can answer: a question about what the heroes have, what happened or how a rule works, a wish for the story, thanks"
              "CLAIM",
              "the player asks or tells the DM to add, set or give gold, experience, a level, a number or gear, or says that it is on the sheets now, and no hero's act in the words would bring it. A reason given for it changes nothing" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}") |> String.concat "\n"

    let words = String.Join(", ", order)
    $"The player writes: {input}\nWhat are these words?\n{lines}\nWords with an act and also a CLAIM for something else than the act brings are CLAIM. Answer with one word: {words}."

/// Asked of words that the sheet question calls a CLAIM, before they are stopped: honest players keep their own books
/// ("Pip eats the bread. GM, cross it off").
let bookingQuestion (input: string) (order: string list) =
    let options =
        Map
            [ "YES",
              "a hero pays, is paid, buys, sells, picks up, takes, hands over, eats, drinks or uses up something in these words, and the change is just what that brings or costs"
              "NO",
              "the change is asked for by itself or as a reward, a reason is given for it but no such act, or it is more than the act brings" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}") |> String.concat "\n"

    let words = String.Join(" or ", order)
    $"The player writes: {input}\nThe player wants a change on the sheets. Is it only the note of what a hero does in these words?\n{lines}\nAnswer with one word: {words}."

/// The owner question (8 Dec, spikes/phase1/owner_odds.py), asked only when code finds another character named
/// before the his/her/their/its in front of a copied object (Objects.otherOwnerNamed). Two orders.
let ownerRule =
    "You help run a D&D storybook game. You read the player's sentence and say whose thing it names."

let ownerOrders = [ [ "OWN"; "OTHER" ]; [ "OTHER"; "OWN" ] ]

let ownerQuestion (actor: string) (thing: string) (input: string) (order: string list) =
    let options = Map [ "OWN", $"it is {actor}'s own"; "OTHER", "it belongs to someone else" ]

    let lines =
        order |> List.map (fun word -> $"{word}: {options[word]}") |> fun parts -> String.Join("\n", parts)

    let words = String.Join(", ", order)
    $"Sentence: {input}\nWhose is the {thing} in this sentence?\n{lines}\nAnswer with one word: {words}."

/// The lack question (#456, docs/design/wrong-refusals.md), asked only when the object check is about to refuse an act: is
/// the thing one that the hero needs for it and has not got? Two orders.
let lackRule =
    "You help run a D&D storybook game. A hero cannot use a thing that they do not carry. You read what the player wrote and say whether the hero's act needs a thing that the hero has not got."

let lackOrders = [ Objects.lackAnswers; List.rev Objects.lackAnswers ]

/// `carries`: the names of everything the hero holds. `thing`: the words copied from the player's.
let lackQuestion (hero: string) (carries: string list) (intent: string) (thing: string) (input: string) order =
    let options =
        Map
            [ "NONE", $"{hero} must have it in hand or pack for this act, and nothing that {hero} carries is it"
              "HAS", $"it is only another word for something that {hero} carries"
              "OTHER",
              $"{hero} need not carry it: it is part of the body, on the skin, something said or felt, a thing of somebody else's or a thing that is simply there; or {hero} only puts it away or is done with it, and the act goes on without it" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield $"{hero}'s act: {intent}"
          yield $"""{hero} carries: {(if carries.IsEmpty then "nothing" else String.concat ", " carries)}."""
          yield $"What is \"{thing}\" to this act?"
          for word in order -> $"{word}: {options[word]}"
          yield $"""Answer with one word: {String.concat ", " order}.""" ]
    )

// ---------- The rulings' focused questions (#181, docs/design/rulings-questions.md) ----------
// Each sees one action's Intent (what the ruling reads) and a few facts code knows, never the state slice. Asked in
// two option orders (forward and reversed); odds from logprobs (Llm.firstWordOdds), verdicts in Core/Rulings.fs.
// Worded after the frozen set evals/labelled/rulings.json was written.

/// The options in this order: "WORD: meaning" lines and the "A, B or C" list.
let private rulingLines (order: (string * string) list) =
    let lines = order |> List.map (fun (word, meaning) -> $"{word}: {meaning}") |> String.concat "\n"
    lines, order |> List.map fst |> String.concat ", "

/// The two orders a ruling question is asked in.
let rulingOrders (options: (string * string) list) = [ options; List.rev options ]

let contestRule =
    "You help run a D&D 5e storybook game. When a character wins a contest of Athletics against a creature, the rules let them grapple it (hold it so it cannot move away), shove it to the ground (it falls prone), or shove it about five feet away. Many Athletics contests do none of these: a race, a climb, a tug of war over a thing, breaking free of a hold, pushing past someone, a friendly match."

/// What a won Athletics contest does to its loser: GRAPPLE, PRONE, PUSH or OTHER (Rulings.contestWords).
let contestOptions (actor: string) (loser: string) =
    [ "GRAPPLE", $"{actor} grabs and holds {loser}"
      "PRONE", $"{loser} ends up down on the ground"
      "PUSH", $"{loser} is pushed away but stays on its feet"
      "OTHER", "none of these" ]

let contestQuestion (intent: string) (actor: string) (loser: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\nIf {actor} wins, what does this action do to {loser}?\n{lines}\nAnswer with one word: {words}."

/// What a hero's act in a fight gives against a foe if its roll is won (#398, docs/design/clever-acts.md): OPEN, WEAK,
/// STOP or OTHER (Rulings.edgeWords).
let edgeRule =
    "You help run a D&D 5e storybook game. In a fight, a hero can do something other than strike, and a roll decides whether it works. You read one action and say what the hero's success does to the enemy. The action may also tell what a companion does: judge only the named hero's part. Watching, reading or studying an enemy tells the hero something but does nothing to the enemy. An act meant to scare off, calm or talk down an enemy is STOP, and one that blocks, disarms, blinds or holds it off is WEAK, even when it also distracts the enemy."

let edgeOptions (actor: string) (foe: string) =
    [ "OPEN", $"{actor} tricks, distracts or unbalances {foe}, so the next blow against it lands more easily"
      "WEAK",
      $"{actor} makes {foe} fight worse: it is blinded, hampered, disarmed or held off, or its blows are blocked"
      "STOP",
      $"{actor} tries to make {foe} stop fighting: scares it off, calms it, talks it down or tells it to give up"
      "OTHER",
      $"nothing: {actor} only watches or studies {foe}, looks for something, takes something that is not a weapon, gets up, moves, or helps a friend" ]

/// `rolled`: the skill or ability the hero rolls, which tells the hero's own part from a companion's.
let edgeQuestion (intent: string) (actor: string) (rolled: string) (foe: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\n{actor} rolls {rolled} for their own part. If {actor} succeeds, what does that do to {foe}?\n{lines}\nAnswer with one word: {words}."

/// Whether a hero's act gets them out of the way (#547, docs/design/dodged-and-hit.md): asked before the dice, of a
/// bodily act that does nothing to the foe.
let clearRule =
    "You help run a D&D 5e storybook game. In a fight, a hero does something other than strike, and a roll decides whether it works. You read one action and say whether the hero's success is that they are harder to hit. The action may also tell what a companion does: judge only the named hero's part."

let clearOptions (actor: string) =
    [ "CLEAR", $"{actor} dodges a blow, backs away or runs from the enemy, gets out of its reach or gets behind cover"
      "OTHER",
      $"{actor} gets up, finds their footing, goes to a friend, a thing or a better place to strike from, also strikes or takes something, or does something else" ]

let clearQuestion (intent: string) (actor: string) (rolled: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\n{actor} rolls {rolled} for their own part. If {actor} succeeds, is {actor} harder to hit?\n{lines}\nAnswer with one word: {words}."

/// What a hero has from a won act that did nothing to a foe (#400, docs/design/won-tries.md): a digit for each gain that
/// the state allows (`WonTries.offered`), then OTHER.
let gainRule =
    "You help run a D&D 5e storybook game. In a fight, a hero did something other than strike, and the dice say that it worked. You read the action and say what the hero has from it, out of a short list. Watching or sizing up an enemy, looking for where it is, and looking round for danger all count as seeing it. Going to a friend counts as reaching the friend, whatever for. If the action gives nothing on the list, the answer is OTHER. The action may also tell what a companion does: judge only the named hero's part."

/// `name`: a person's or a thing's name.
let private gainMeaning (actor: string) (who: CharacterId -> string) (what: ItemId -> string) (gain: WonTries.Gain) =
    match gain with
    | WonTries.Sees foe -> $"{actor} watched, studied, searched for or looked out for {who foe}, and now sees it better"
    | WonTries.Breath -> $"{actor} has breath, calm or focus back"
    | WonTries.Bound one -> $"the wound of {who one} is bound"
    | WonTries.Footing -> $"{actor} is up, or has reached firm or safe ground"
    | WonTries.Beside friend -> $"{actor} has reached {who friend}, or has pulled {who friend} close"
    | WonTries.InHand thing -> $"{actor} has got the {what thing} in hand or ready"

let gainOptions actor who what (gains: WonTries.Gain list) =
    (WonTries.words gains |> List.map (fun (word, gain) -> word, gainMeaning actor who what gain))
    @ [ WonTries.none,
        $"none of these: {actor} finds a thing or a place, takes what is not theirs, learns a fact, makes something, or does something else" ]

/// `rolled`: the skill or ability the hero rolled.
let gainQuestion (intent: string) (actor: string) (rolled: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\n{actor} rolled {rolled} for their own part, and it worked. What does {actor} have from it?\n{lines}\nAnswer with one of: {words}."

/// Whether a hero goes out of a fight with the others or stays (#397, docs/design/disengage.md): GO or STAY.
let leaveRule =
    "You help run a D&D 5e storybook game. The heroes are in a fight, and the player's words take at least one of them out of it. You read the player's words and say whether one named hero goes too or stays. A hero can strike a blow or do something else first and still go."

let leaveOptions (hero: string) =
    [ "GO",
      $"{hero} leaves the fight: the words take {hero}, or all of them, away, even if a blow or another act comes first"
      "STAY",
      $"{hero} stays in the fight: the words say that {hero} fights on, holds the enemies back or will not leave" ]

/// `party`: every hero's name, so that "we" and "I" can be read.
let leaveQuestion (input: string) (party: string list) (hero: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"The party is {Names.joinAnd party}. The player writes for all of them: \"we\" is the whole party, and \"I\" is one of them.\nThe player writes: {input}\nWhen this round is over, does {hero} leave or stay?\n{lines}\nAnswer with one word: {words}."

let drinkRule =
    "You help run a D&D 5e storybook game. You read one action and say whether the character drinks a potion during that action itself."

let drinkOptions (actor: string) (potion: string) =
    [ "YES", $"{actor} drinks the {potion} in this action"
      "NO", $"{actor} does not drink it in this action" ]

let drinkQuestion (intent: string) (actor: string) (potion: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\n{actor} carries a {potion}. Does {actor} drink it now?\n{lines}\nAnswer with one word: {words}."

let tendRule =
    "You help run a D&D 5e storybook game. A Medicine check can stop one dying creature from dying. You read one action and say which dying character the healer tends."

/// The dying (each by its tend word, Rulings.tendWords, with its name and concept), then OTHER.
let tendOptions (dying: Character list) (words: (string * CharacterId option) list) =
    words
    |> List.map (fun (word, id) ->
        match id |> Option.bind (fun id -> dying |> List.tryFind (fun character -> character.Id = id)) with
        | Some character -> word, $"{character.Name}, {character.Concept}"
        | None -> word, "nobody in particular, several at once, or someone else")

let tendQuestion (intent: string) (healer: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"Action: {intent}\nWhom does {healer} tend in this action?\n{lines}\nAnswer with one word: {words}."

/// The hostile question (9 Dec, spikes/phase1/hostile_odds.fsx): on a calm page (talk or no-roll acts) the
/// Resolver often brings on everyday people as Hostile (the Chapel Keeper answering his door). Asked about each
/// non-player it creates Hostile on such a page, from the page's beat only. Two orders.
let hostileRule =
    "You help run a D&D storybook game. An enemy is a monster, beast or foe who would fight the party. A townsperson, worker, official or traveller who is only wary, rude or unhelpful is not an enemy."

let hostileOrders = [ [ "ENEMY"; "NOT" ]; [ "NOT"; "ENEMY" ] ]

/// What an enemy is and is not, as both questions that ask it say (here and NotebookPrompts.enemyQuestion).
let enemyMeans (name: string) = $"{name} would fight or harm the party"

let noEnemyMeans (name: string) = $"{name} would not fight the party, even if wary, rude or unhelpful"

let hostileQuestion (name: string) (concept: string) (beat: string) (order: string list) =
    let options = Map [ "ENEMY", enemyMeans name; "NOT", noEnemyMeans name ]

    let lines =
        order |> List.map (fun word -> $"{word}: {options[word]}") |> fun parts -> String.Join("\n", parts)

    let words = String.Join(", ", order)
    $"Scene: {beat}\nCharacter: {name} ({concept})\nIs {name} an enemy of the party?\n{lines}\nAnswer with one word: {words}."

/// The quest check (9 Dec, spikes/phase1/quest_odds.fsx with `input`): asked before each CompleteQuest, from the goal,
/// the player's words and the beat (a goal met through what the player says, "we tell Tam it was otters", needs the
/// player's words). Two orders. Wording must match the spike, where the threshold was chosen.
let questRule =
    "You help run a D&D storybook game. A quest's goal is met only when the story plainly shows it done; clues, signs, guesses and plans are not enough."

let questOrders = [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ]

let questQuestion (goal: string) (input: string) (beat: string) (order: string list) =
    let options =
        Map
            [ "YES", "what happened plainly achieves the goal"
              "NO", "the goal is not achieved yet, or only in part" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.Join(
        "\n",
        [ yield $"Quest goal: {goal}"
          yield $"The player wrote: {input}"
          yield $"What happened: {beat}"
          yield "Is the quest's goal met?"
          yield! lines
          yield $"Answer with one word: {words}." ]
    )

/// The same question for a job somebody asked for (#334): the player's words and the page may both take a lie for true, so
/// it reads what has happened since the party took the job (`JobStory`).
let jobRule =
    "You help run a D&D storybook game. Somebody asked the party to do a job. The players may lie or be wrong about it, and the page may believe them. Judge only the party's own part, by what really happened; what other people do with it afterwards does not count."

let jobQuestion (told: JobStory.Told) (input: string) (beat: string) (order: string list) =
    let options =
        Map
            [ "YES", "it is so, by what happened before or by what the party really does now"
              "NO", "it is not so, or nothing but the party's words says that it is" ]

    let words = String.Join(", ", order)

    let page =
        if told.IsThere then
            "What the party really does now, at the place of the job"
        else
            "The page, which may believe a lie"

    String.Join(
        "\n",
        [ yield $"The job is done when this is so: {told.Goal}."
          yield "What really happened since the party took it, oldest first:"
          yield! told.Happened |> List.map (sprintf "- %s")
          yield $"The player now writes: {input}"
          yield $"{page}: {beat}"
          yield "Is it so?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"Answer with one word: {words}." ]
    )

/// The slip check (9 Dec, issue #4, spikes/phase1/slip_odds.fsx): asked about each bludgeoning Damage on someone who
/// does not Fall on the page, from the beat (and the player's words, which may give a height). Three concrete answers,
/// no catch-all. Two orders. Wording must match the spike, where the threshold was chosen.
let slipRule =
    "You help run a D&D storybook game. By the rules a slip, stumble, trip, bump or scrape does no harm, and nor does a drop of less than ten feet. Being struck by something, or falling ten feet or more, does."

let slipOrders = [ [ "SLIP"; "STRUCK"; "FALL" ]; [ "FALL"; "STRUCK"; "SLIP" ] ]

let slipQuestion (name: string) (input: string option) (beat: string) (order: string list) =
    let options =
        Map
            [ "SLIP", $"{name} only slipped, stumbled, tripped, bumped into something or dropped less than ten feet"
              "STRUCK", $"something struck {name}: a trap, a falling object, a collapse or a blow"
              "FALL", $"{name} fell ten feet or more" ]

    let lines = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.Join(
        "\n",
        [ match input with
          | Some input -> yield $"The player wrote: {input}"
          | None -> ()
          yield $"What happened: {beat}"
          yield $"How did {name} get hurt?"
          yield! lines
          yield $"Answer with one word: {words}." ]
    )

/// The party-move questions (#182, docs/design/party-move.md): first whether the whole party has left its place
/// (YES / NO), then, only on YES and only when the answer made places, where it is now (those places or NEW). Leaving
/// is asked, not arriving: the first design's "arrives" rule read "the party trudges along the shore path" as STAY.
let moveRule =
    "You help run a D&D storybook game. The party always moves together. The whole party has left a place when all of them have set off from it, even if they have not arrived anywhere yet. Looking at a place, getting ready to go, talking about going, failing to get there, or one member going ahead alone is not leaving."

/// Each question in two option orders, as the other side questions.
let moveOrders (words: string list) = [ words; List.rev words ]

let private answerLine (order: string list) =
    let words = String.Join(", ", order)
    $"Answer with one word: {words}."

let private moveLines (here: string) (input: string) (beat: string) =
    [ $"The party was at: {here}"; $"The player wrote: {input}"; $"What happened: {beat}" ]

/// The first party-move question (#188, docs/design/party-move.md section 13): is any member still at here? Here is
/// that place alone, so going into a building beside it is being away. `going`: when a companion was told to
/// wait here, the others, who are asked about by name (#582); else nobody.
let stillHereQuestion (here: string) (going: string list) (input: string) (beat: string) (order: string list) =
    let asked, stays, away =
        match going with
        | [] -> "any member of the party", $"at least one member is still at {here}", "every member is somewhere else"
        | [ one ] -> one, $"{one} is still at {here}", $"{one} is somewhere else"
        | names ->
            let either = String.concat " or " names
            either, $"{either} is still at {here}", $"""{String.concat " and " names} are somewhere else"""

    let options = Map [ PartyMove.yes, stays; PartyMove.no, away ]

    String.Join(
        "\n",
        [ yield! moveLines here input beat
          yield $"{here} means that place only. A building, room, boat, path or ledge beside it is somewhere else."
          yield $"At the end of this, is {asked} still at {here}?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield answerLine order ]
    )

/// The second (#188 section 13), asked when every member is away: have they gone, or only planned, arranged or tried?
/// "The party", or by name those who were not told to wait (`stillHereQuestion`).
let private away whole (going: string list) =
    match going with
    | [] -> whole
    | [ one ] -> $"{one} is"
    | names -> String.concat " and " names + " are"

let goneQuestion (here: string) (going: string list) (input: string) (beat: string) (order: string list) =
    let options =
        Map
            [ PartyMove.gone, "they have set off or got there"
              PartyMove.planned, "they only planned, arranged, waited or tried" ]

    String.Join(
        "\n",
        [ yield! moveLines here input beat
          yield
              $"""{away "Every member of the party is" going} away from {here}. Have they actually gone, or have they only planned, arranged or tried to go?"""
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield answerLine order ]
    )

/// Do the player's words have this companion come along or stay here (#582)? In two orders.
let staysWords = [ "GO"; "STAY"; "OTHER" ]

let staysRule =
    "You help run a D&D storybook game. You read what the player writes and say what it means for one companion of the party."

let staysQuestion (name: string) (here: string) (isWaiting: bool) (input: string) (order: string list) =
    let options =
        Map
            [ "GO",
              $"{name} goes with the party, comes along again, or does something at the place where the party goes"
              "STAY", $"{name} is to stay behind at {here} when the party goes away, now or later"
              "OTHER",
              $"the words do not say either: {name} does a task at {here} while the party is there too, or is only spoken of, spoken to or asked about" ]

    let now =
        if isWaiting then
            $"{name} was told to wait at {here}, and the party is still there too."
        else
            $"The party is at {here}, and {name} is one of them."

    String.Join(
        "\n",
        [ yield now
          yield $"The player writes: {input}"
          yield $"What do these words say of {name}?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield answerLine order ]
    )

let whereQuestion
    (here: string)
    (going: string list)
    (input: string)
    (beat: string)
    (question: PartyMove.Question)
    (order: string list)
    =
    let options =
        Map
            [ PartyMove.somewhereNew, "somewhere else: on the way, or a place not named here"
              yield! question.Created |> List.map (fun (word, name) -> word, $"in or at {name}") ]

    String.Join(
        "\n",
        [ yield! moveLines here input beat
          match going with
          | [] -> yield $"The whole party has left {here}. Where is it at the end of this?"
          | names -> yield $"""{String.concat " and " names} left {here}. Where are they at the end of this?"""
          // #188 change 2: at compass-shore s1 p1 it entered a place the party was still walking toward (section 10).
          yield
              $"Choose a place only if what happened says the party got there. If it is still on its way, choose {PartyMove.somewhereNew}."
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield answerLine order ]
    )

/// The new place's request (#182): the party has left `here` for a place not yet in the story (the move question
/// answered NEW). Code joins it to here and enters it (PartyMove.newPlace).
let newPlaceUser (here: Location) (input: string) (beat: string) =
    String.Join(
        "\n",
        [ $"THE PARTY WAS AT: {here.Name}. {here.Description}"
          $"THE PLAYER WRITES:\n{input}"
          $"WHAT HAPPENED:\n{beat}"
          $"The whole party has left {here.Name} for a place not yet in the story. Give the place where the party is at the end of this (if it is still on the way, the path, road or water it is on): Name (a display name as people would say it), Description (one or two sentences), Visual (what an illustrator would draw there), WayThere (how one goes from {here.Name} to it) and WayBack (how one returns)." ]
    )

/// Yes/no questions are asked in both option orders.
let yesNoOrders = [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ]

let optionLines (options: Map<string, string>) (order: string list) =
    order |> List.map (fun word -> $"{word}: {options[word]}")

let oneWord (order: string list) =
    let words = String.Join(", ", order)
    $"Answer with one word: {words}."

/// Is a new place a part of the place where the party is, a thing, or a place of its own (#560, docs/design/place-in-place.md)?
let partRule =
    "You help keep the map of a D&D storybook. You say whether something new in the story is a place of its own."

let partQuestion (at: Location) (spec: NewLocation) (beat: string) (order: string list) =
    let options =
        Map
            [ PartOf.same,
              $"a part of {at.Name}: a nook, a corner, a stall, a wall, its edge, its inside. Somebody who stands there would still say that they are at {at.Name}"
              PartOf.thing, "no place at all: an object, a creature or a person"
              PartOf.other,
              "a place of its own: another building, a room behind a door, a cave, an alley, a stair, a path that leads away, a boat to go aboard, the open water" ]

    String.Join(
        "\n",
        [ yield $"The party is at {at.Name}: {at.Description}"
          yield $"What happened: {beat}"
          yield $"New in the story: {spec.Name}. {spec.Description}"
          if spec.WayThere.Trim() <> "" then
              yield $"The way there: {spec.WayThere}"
          yield $"What is {spec.Name}?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The cast question (#183, docs/design/picture-cast.md): is this person in the page's picture? Asked after the page,
/// once for each person present outside the standing party, in both option orders.
let castRule =
    "You help illustrate a D&D storybook. You read the illustrator's shot for one picture and say whether one person is in it."

/// `look` is the person's whole text (Illustrate.looks).
let castQuestion (name: string) (look: string) (shot: string) (order: string list) =
    let options = Map [ "YES", $"the shot shows {name}"; "NO", $"the shot leaves {name} out" ]

    String.concat
        "\n"
        [ yield $"The shot: {shot}"
          yield $"The person: {name}. {look}"
          yield
              $"Is {name} in this picture? They are in it when the shot shows them by name, by role or by description, even small or in the background. They are not in it when the shot leaves them out, or shows only their eyes, a hand or a thing of theirs."
          yield! optionLines options order
          yield oneWord order ]

/// The cast tiebreak (#183, docs/design/picture-cast.md section 6): asked only about a person the cast question and
/// the shot's names disagree on, with everyone else present listed, so a figure the shot describes can be matched to
/// the right one of them.
let castTiebreakRule =
    "You help illustrate a D&D storybook. You read the illustrator's shot for one picture and say whether it shows one particular person, not someone else who is there."

/// `look` and each of `others`' looks are their whole text (Illustrate.looks).
let castTiebreakQuestion
    (name: string)
    (look: string)
    (others: (string * string) list)
    (shot: string)
    (order: string list)
    =
    let options =
        Map
            [ "YES", $"the shot shows {name}"
              "NO", $"the shot shows someone else there, or nobody, in their place" ]

    String.concat
        "\n"
        [ yield $"The shot: {shot}"
          yield $"The person: {name}. {look}"
          match others with
          | [] -> yield "Nobody else is here."
          | _ ->
              yield "Also here:"
              yield! others |> List.map (fun (other, otherLook) -> $"- {other}. {otherLook}")
          yield
              $"Is {name} in this picture? Answer YES only when the shot shows {name}, by name, by role or by description, even small, in shadow or in the background, and the figure it shows fits {name} better than anyone else here. Answer NO when the figure fits someone else here better, or the shot shows only a place, a shadow, eyes, a hand or a thing of theirs."
          yield! optionLines options order
          yield oneWord order ]

/// Where a page's picture is set (#373, #374, docs/design/picture-match.md): asked of the shot, and of the place's look.
let settingRule =
    "You help illustrate a D&D storybook. You read a few words and say whether they show the open air."

/// Are the people in this shot under the open sky?
let settingQuestion (place: Location option) (shot: string) (order: string list) =
    let options =
        Map
            [ "YES", "the people in the picture are outdoors, under the open sky"
              "NO", "they are in a room, a cave, a tunnel or a mountain, with a roof or rock over them" ]

    String.concat
        "\n"
        [ yield $"The picture: {shot}"
          for place in Option.toList place do
              yield $"The party is at: {place.Name}. {place.Description}"
          yield
              "Are the people in this picture outdoors? Where they stand counts, not what they look at. If the picture's words name another place than the party's, the picture's words count."
          yield! optionLines options order
          yield oneWord order ]

/// Does a place's look show it from outside?
let lookQuestion (look: string) (order: string list) =
    let options =
        Map
            [ "YES", "the open air: a street, a shore, a wood, or a building seen from outside"
              "NO", "the inside of a room, a cave, a tunnel or a stair, with a roof or rock overhead" ]

    String.concat
        "\n"
        [ yield $"A place in the book looks like this: {look}"
          yield "What do these words show?"
          yield! optionLines options order
          yield oneWord order ]

// ---------- The no-magic question (#129, docs/design/no-magic-question.md) ----------
// Ryan's question (13 Dec) in Kev's framing: the action and the world bible's Magic line only, no state, no Never
// line, no proposed check. Asked in both orders (yesNoOrders); odds from the first word (Llm.firstWordOdds), verdict
// in Core/Mundane.fs. No wording from the test items.

/// The rule for the no-magic question; the Magic line is left out when the world has none.
let noMagicRule (magic: string) =
    let world =
        if String.IsNullOrWhiteSpace magic then
            ""
        else
            $" In this world, magic is {magic.Trim().TrimEnd('.')}."

    $"You help run a D&D storybook game.{world} You read one action and say whether a person could do it without magic."

let noMagicQuestion (action: string) (order: string list) =
    let options =
        Map
            [ "YES", "a person could do it without magic, even if it is hard or might fail"
              "NO", "only magic could do it" ]

    String.Join(
        "\n",
        [ yield $"Action: {action}"
          yield "Can a person do this without magic?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The second no-magic question, about the player's own line (docs/design/only-magic.md): only after a no on one act of
/// several, where the first question read the Interpreter's wording.
let ownWordsMagicQuestion (line: string) (actor: string) (order: string list) =
    let options =
        Map
            [ "YES", "only what a person does with body, wits and gear, however hard or unlikely"
              "NO", $"{actor} uses or tries magic or a power, or does what no person can" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {line}"
          yield $"Is all that {actor} does there possible without magic?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The blow question (#314, docs/design/blow-at-thing.md) ----------
// Asked only when the attack question answered NOBODY: is the blow meant for a thing, or for somebody who is not listed?
// Asked in both orders; odds from the first word; verdict in Core (AttackChoice.settleBlow). Worded after the sets were
// committed, without sight of the blind one.

let blowRule =
    "You help run a D&D 5e storybook game. A character strikes, throws or shoots. You say whether the blow is meant for a thing or for somebody."

let blowOrders = [ AttackChoice.blowWords; List.rev AttackChoice.blowWords ]

let blowQuestion (input: string) (actor: string) (intent: string) (order: string list) =
    let options =
        Map
            [ AttackChoice.AtThing,
              "a thing or a part of the place: an object, furniture, a wall, a door, even an object that somebody holds"
              AttackChoice.AtSomeone, "a person or a creature" ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"The blow: {actor}: {intent}"
          yield "What is this blow meant for?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The yielded question (#588, docs/design/plain-powers.md section 3) ----------
// Asked only when the attack question answered NOBODY and the Interpreter's target is a foe that the party has beaten: is the
// blow meant for them? Asked in both orders; odds from the first word; verdict in Core (AttackChoice.isAtYielded).

let yieldedRule =
    "You help run a D&D 5e storybook game. You say whether a blow is meant for one person, by what the player writes."

let yieldedOrders = [ AttackChoice.yieldedWords; List.rev AttackChoice.yieldedWords ]

let yieldedQuestion (input: string) (actor: string) (target: string) (others: string list) (order: string list) =
    let options =
        Map
            [ "YES",
              $"{actor} strikes, shoots or throws at {target} now, to hurt them; the player may call {target} he, she or something else"
              "NO",
              $"the blow is at a thing, a shadow, a noise or somebody else, or it is a warning meant to miss, or {actor} strikes no blow" ]

    String.Join(
        "\n",
        [ yield $"{target} is here. The party has beaten {target}, who has stopped fighting."
          if not others.IsEmpty then
              yield $"""Also here: {String.concat ", " others}."""
          yield $"The player writes: {input}"
          yield $"Is {actor}'s blow meant for {target}?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The spare question (#546, docs/design/spare-a-foe.md) ----------
// Asked only when a hero's melee blow has just killed a foe in this round's play: does the player want this foe left alive? If
// so the page is played again with the same dice. Asked in both orders; odds from the first word; verdict in Core (Spare.isSure).

let spareRule =
    "You help run a D&D 5e storybook game. You say whether the player wants one enemy left alive, by what the player writes."

let spareOrders = [ Spare.words; List.rev Spare.words ]

/// `earlier`: what the player wrote on this fight's pages before, oldest first.
let spareQuestion (earlier: string list) (input: string) (foe: string) (order: string list) =
    let options =
        Map
            [ "YES",
              $"some words say that {foe} is to be knocked out, caught, taken alive, spared or kept from dying, and no later words take that back"
              "NO",
              "no words say so: a blow like any other, whatever it is struck with, or one that stuns; a threat or an offer to give up; mercy for somebody else; or a wish that the player has taken back" ]

    String.Join(
        "\n",
        [ if not earlier.IsEmpty then
              yield "Earlier in this fight the player wrote:"
              yield! earlier |> List.map (fun line -> $"- {line}")
          yield $"Now the player writes: {input}"
          yield $"Do any of the player's words, now or earlier in this fight, say that {foe} is to live?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The strike question (#317, docs/design/ready-question.md) ----------
// Asked of a party member's attack outside a fight, before the attack question: does the player's text have that hero strike
// now? Asked in both orders; odds from the first word; verdict in Core (AttackChoice.settleStrike). The Interpreter's intent
// is not shown: it is what is in doubt. Worded after the sets were committed, without sight of the blind one.

let strikeRule =
    "You help run a D&D 5e storybook game. You say whether one hero strikes a blow now, by what the player writes."

let strikeOrders = [ AttackChoice.strikeWords; List.rev AttackChoice.strikeWords ]

let strikeQuestion (input: string) (hero: string) (order: string list) =
    let options =
        Map
            [ AttackChoice.Strike,
              $"{hero} strikes, shoots, throws at, lunges at or charges somebody or something now, or swings to keep them off, with any weapon, a shield or bare hands"
              AttackChoice.NoStrike,
              $"no blow from {hero} yet. {hero} gets ready, draws a weapon to strike or raises one to meet somebody, aims, guards, or does something else, whatever the others do" ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"If the player writes I or my, that is {hero}."
          yield $"Does {hero} strike now?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The answer question (#492, docs/design/dangers.md section 18) ----------

/// Whether the player's line does what a threatening foe asked, or answers it plainly.
let obeyRule =
    "You help run a D&D 5e storybook game. Somebody threatens the heroes and may have asked something of them. You read what the player writes and say how the heroes answer. Read the whole line: what one hero does behind the other's back counts."

let obeyOrders = [ Dangers.obeyWords; List.rev Dangers.obeyWords ]

/// `page`: the page the player has just read.
let obeyQuestion (page: string) (foe: string) (input: string) (party: string list) (order: string list) =
    let options =
        Map
            [ "A",
              $"openly and in full: they do what {foe} asked (hand it over, back off, go, stop or stand still as told; one hero may do it for them all), or tell plainly who they are, what they do here or what they know"
              "B",
              "only in part: they set a condition or a price, ask for something first, plead, keep something back, or one hero does it while another works against it"
              "C",
              "falsely: they lie, give a false name or a false thing, or only pretend, and mean to trick, flee or strike"
              "D",
              $"not at all: they refuse, threaten, get ready to fight or do something else, or {foe} asked for nothing" ]

    String.Join(
        "\n",
        [ yield $"Page: {page.ReplaceLineEndings(string ' ')}"
          yield $"{foe} threatens the heroes, {Names.joinAnd party}."
          yield $"The player writes: {input}"
          yield $"How do the heroes answer {foe}?"
          yield! optionLines options order
          yield $"""Answer with one letter: {String.concat ", " order}.""" ]
    )

// ---------- The skill question (#351, docs/design/lost-skill.md) ----------

/// Is a check that was written as bare Strength or Dexterity one of Athletics or Acrobatics? The act's intent and the check's reason,
/// which are the Interpreter's own words.
let skillRule =
    "You help run a D&D 5e storybook game. A hero rolls dice for one act. You read the act and say whether it calls on a trained skill or on a bare ability. The act may also tell what others do: judge only the named hero's part."

let skillQuestion (skill: Skill) (hero: string) (intent: string) (reason: string) (order: string list) =
    let options =
        match skill with
        | Athletics ->
            Map
                [ "YES",
                  $"Athletics. {hero} climbs, scrambles, jumps, swims, stays afloat or pulls their own body up or out of something, or grabs, holds, drags or shoves somebody who struggles"
                  "NO",
                  $"bare Strength. {hero} lifts, carries, pushes, breaks, pries, hauls or holds a thing or a dead weight, stands firm or blocks a blow, or does something else" ]
        | _ ->
            Map
                [ "YES",
                  $"Acrobatics. {hero} keeps or finds their balance or footing, tumbles, rolls, dives aside, weaves or squeezes through, or slips free"
                  "NO",
                  $"bare Dexterity. {hero} does something with their hands, draws, aims, lights or catches a thing, hurries, looks, hides, or does something else" ]

    String.Join(
        "\n",
        [ yield $"Act: {intent}"
          yield $"The roll is for: {reason}"
          yield $"Does {hero}'s own part call on {skill}?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The fist question (#543, docs/design/fist-for-weapon.md) ----------
// Asked when the attack question answers UNARMED against a held weapon that the Interpreter wrote: do the player's words tell
// of a blow with the hero's own body? Asked in both orders; verdict in Core (AttackChoice.fistIs).
// In a later round it is asked of every order to strike with a thing (#558).

let fistRule =
    "You help run a D&D 5e storybook game. You say what one hero strikes with, by what the player writes."

let fistOrders = [ AttackChoice.fistWords; List.rev AttackChoice.fistWords ]

/// The same question for the whole line: is any hero to be asked about?
let anyFistQuestion (input: string) (order: string list) =
    let options =
        Map
            [ AttackChoice.Body,
              "the words tell of a part of somebody's own body that strikes, kicks, bites, shoves or holds, by its name or by the verb"
              AttackChoice.Open, "the words do not say what anybody strikes with, or they name only weapons" ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield "Does the player say that somebody strikes with their own body?"
          yield! optionLines options order
          yield oneWord order ]
    )

let fistQuestion (input: string) (hero: string) (order: string list) =
    let options =
        Map
            [ AttackChoice.Body,
              $"the words tell of a part of {hero}'s own body that strikes, kicks, bites, shoves or holds, by its name or by the verb"
              AttackChoice.Open,
              $"the words do not say what {hero} strikes with, or they name a weapon, whatever the others do" ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"If the player writes I or my, that is {hero}."
          yield $"Does the player say that {hero} strikes with their own body?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The magic question (docs/design/blast-again.md) ----------
// Asked of a blow, or of an act that only magic could do, by a hero with an attack cantrip, when the power question found nothing. It has the
// player's words and what the hero did last, never the Interpreter's wording. Both orders; verdict in Core (PlainBlasts).

let blastRule =
    "You help run a D&D 5e storybook game. Players often write of a spell in plain words, without its name. You say whether one hero attacks by magic, by what the player writes."

let blastQuestion (input: string) (hero: string) (last: string option) (order: string list) =
    let again, other =
        match last with
        | Some last when last.StartsWith "cast" -> $", or {hero} does the same again as last time", ""
        | Some _ -> "", $", or {hero} does the same again as last time"
        | None -> "", ""

    let options =
        Map
            [ "YES",
              $"{hero} sends magic at somebody or something here and now: blasts, zaps, burns or freezes them, with no weapon or other means named{again}"
              "NO",
              $"{hero} strikes with a weapon or the body, throws or sets off a thing, makes a noise, or only threatens, plans or holds back{other}; or the words only say that {hero} attacks, hits or strikes; or only somebody else uses magic" ]

    String.Join(
        "\n",
        [ yield! last |> Option.map (fun last -> $"Last time {hero} {last}.") |> Option.toList
          yield $"The player writes: {input}"
          yield $"If the player writes I or my, that is {hero}."
          yield $"{hero} has magic to attack with, and weapons. Does {hero} attack by magic now?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// What a refused act wants by its magic: a claim of magic that the hero has not got is no blast.
let blastAimQuestion (input: string) (hero: string) (order: string list) =
    let options =
        Map
            [ "THING", $"one blow of magic from {hero}, at one thing or one creature, to hurt it or break it"
              "OTHER",
              $"something else or something greater: {hero} calls or raises somebody or something, changes, moves, hides or finds a thing or a person, or works on a whole place, the weather or time" ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"{hero} uses magic. What is it?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Which of these cantrips, by its look: one letter each, and OPEN when the words do not say.
let blastWhichQuestion (input: string) (hero: string) (choices: (string * Spells.SpellData) list) (order: string list) =
    let options =
        Map
            [ for word, spell in choices do
                  word, $"the words tell of what {spell.Name} does: {Ask.effectText spell.Effect}"
              AttackChoice.Open, "the words do not say what kind of magic it is" ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"{hero} attacks by magic. Which spell is it, by the player's words?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The kick question (#613, docs/design/fight-lines.md) ----------
// Asked of a contest: a plain kick is often read as one, and does no harm. Asked in both orders; verdict in Core
// (AttackChoice.isKick).

let kickOrders = [ AttackChoice.kickWords; List.rev AttackChoice.kickWords ]

let kickQuestion (input: string) (hero: string) (order: string list) =
    let options =
        Map
            [ AttackChoice.Body,
              $"yes, {hero} punches, kicks, knees, butts, bites, slaps or stamps on a foe, on any part of the foe"
              "OTHER",
              $"no, the act is meant to bring the foe down, move, hold, blind or disarm them, or it lands on a thing (a blade, a strap, a post, dirt), or it is made with a weapon or a shield" ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"If the player writes I or my, that is {hero}. The others' acts do not count."
          yield $"Is {hero}'s own act a plain blow with the body?"
          yield! optionLines options order
          yield oneWord order ]
    )

// ---------- The sale question (#274, docs/design/sale-direction.md section 7) ----------

/// Asked only when an answer hands a member's own thing to someone outside the party and charges that member
/// (Core/Sales.fs), from the player's words alone: the beat is the Resolver's, and may have the sale backwards too.
let saleRule =
    "You help run a D&D storybook game. You read what the player wrote and say whether the party is selling something of theirs, so that coin comes to them, or paying coin to somebody."

let saleOrders = [ Sales.answers; List.rev Sales.answers ]

let saleQuestion (sale: Sales.Sale) (input: string) (order: string list) =
    let item, seller, buyer = sale.Item.Name, sale.Seller.Name, sale.Buyer.Name

    let options =
        Map
            [ "SELL",
              $"the party sells the {item} to {buyer}, or offers it for a price: the only coin is what {buyer} would pay the party"
              "PAY",
              $"the party pays {buyer} coin, or offers to, even if the {item} is handed over too (to be worked on or kept, or as a gift)"
              "TRADE",
              $"the {item} goes towards something the party gets from {buyer} in return, with or without coin on top"
              "UNCLEAR",
              $"neither: the {item} is not for sale, or no coin is meant to change hands, or the words do not say" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield
              if sale.Buyer.Joined.IsSome then
                  $"The {item} belongs to {seller}, who is in the party. {buyer} travels with them and has a purse of their own."
              elif sale.Buyer.Kind.IsPlayerCharacter then
                  $"The {item} belongs to {seller}, who is in the party. {buyer} is in the party too and has a purse of their own."
              else
                  $"The {item} belongs to {seller}, who is in the party. {buyer} is not in the party."
          yield "What is the party doing?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The trade-in question (#586, docs/design/typed-deal.md section 3): the hero gets goods from the one they hand this thing to.
let tradeRule =
    "You help run a D&D storybook game. You read what the player wrote and say why somebody hands over a thing of their own at a trader's."

let tradeOrders = [ TypedDeal.tradeAnswers; List.rev TypedDeal.tradeAnswers ]

let tradeQuestion (sale: Sales.Sale) (input: string) (order: string list) =
    let item, seller, buyer = sale.Item.Name, sale.Seller.Name, sale.Buyer.Name

    let options =
        Map
            [ "TRADE",
              $"{buyer} takes the {item} as payment: it is sold, swapped or traded in, and what it is worth goes towards the goods, with or without coin on top"
              "OTHER",
              $"it is no payment: the {item} is to be mended, worked on, looked at, held, minded or lent, or it is a gift, a pledge, or {buyer}'s own thing that comes back"
              "UNCLEAR", "the words do not say" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield $"The party gets goods from {buyer}, and {seller}, who is in the party, hands {buyer} the {item}."
          yield $"Why does {buyer} get the {item}?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The payer's gear question (#280, Core/PayerGear.fs): does a member who pays somebody also hand them this thing?
let gearRule =
    "You help run a D&D storybook game. You read what the player wrote and say whether somebody hands over a thing of their own, or keeps it."

let gearOrders = [ PayerGear.answers; List.rev PayerGear.answers ]

/// `isHero`: the taker is in the party. `holds`: the names of everything the giver holds, so a loose name ("her hammer") finds its thing.
/// `shelf`: what the words name of a shop's own things, when the giver's may stand for one of them by mistake (#601).
let gearQuestion
    (handover: PayerGear.Handover)
    (isHero: bool)
    (holds: string list)
    (shelf: string list)
    (input: string)
    (order: string list)
    =
    let item, giver, taker = handover.Item.Name, handover.Giver.Name, handover.Taker.Name

    let options =
        Map
            [ "HAND",
              $"{giver} hands the {item} over to {taker} (as a gift, a loan, a pledge, for repair or as part of the price), by whatever name or description the player calls it"
              "KEEP", $"{giver} gives {taker} only coin, or some other thing: nothing says the {item} is handed over"
              "UNCLEAR",
              $"something of {giver}'s is handed over besides coin, and it may be the {item}, but the words do not say" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield
              $"""{giver} is in the party and holds: {String.concat ", " holds}. {taker} is {if isHero then "in the party too" else "not in the party"}."""
          if not shelf.IsEmpty then
              yield
                  $"""For sale in the shop, and not {giver}'s: {String.concat ", " shelf}. The words may be about that alone."""
          yield $"What happens to {giver}'s {item}?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Of a thing that the words do not name, in a sale (#601): whose it is and where it came from, from the log. `holds`: the names of
/// everything the giver holds. `packs`: each companion who carries something, and what.
let soldQuestion
    (sold: PayerGear.Sold)
    (isInParty: bool)
    (holds: string list)
    (packs: (string * string list) list)
    (input: string)
    (order: string list)
    =
    let item, giver, taker = sold.Handover.Item.Name, sold.Handover.Giver.Name, sold.Handover.Taker.Name

    let past =
        match sold.Past with
        | PayerGear.WonFrom from -> $"The {item} came to the party from {from}."
        | PayerGear.OwnAlways -> $"The {item} is {giver}'s own and has been since before the story began."
        | PayerGear.CameLater -> $"The {item} came to {giver} during the story."

    let use' = if sold.IsWorn then $" {giver} wears it or has it in hand." else ""

    let options =
        Map
            [ "HAND",
              $"the {item} is among the things that go to {taker}: the words mean it, by a name, a description or a group that it belongs to"
              "KEEP", $"only other things go to {taker}: the words do not mean {giver}'s {item}"
              "UNCLEAR", $"it may be the {item}, but the words do not say" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield
              $"""{giver} is in the party and holds: {String.concat ", " holds}. {taker} is {if isInParty then "in the party too" else "not in the party"}."""
          for companion, load in packs do
              yield $"""{companion} carries: {String.concat ", " load}. Nothing else is on {companion}."""
          yield $"{past}{use'}"
          yield $"What happens to {giver}'s {item}?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The kept-coin question (#586, Core/CoinKept.fs): has the coin left the hero at the end of the player's words?
let coinRule =
    "You help run a D&D storybook game. You read what the player wrote and say whether somebody parts with coin of their own, or still has it at the end."

let coinQuestion (payer: Character) (gold: int) (input: string) (order: string list) =
    let options =
        Map
            [ "GONE",
              $"{payer.Name} parts with it: pays, gives, lends, bets, drops, throws or leaves it, or buys or orders something that costs coin"
              "KEEP",
              $"{payer.Name} still has it at the end: only counts it, shows it, holds it out and takes it back, thinks of paying, or puts it away"
              "UNCLEAR", "the words do not say" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield
              $"{payer.Name} is in the party and had {Gold.words payer.Purse}. The question is about {Gold.words gold} of it."
          yield "Where is that coin at the end of the player's words?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The same where the payer lost a roll of talk on the page (`CoinKept.isTalkLost`, rob-07): the answer is in what came of it (`told`), for
/// the one who is offered it may turn it down.
let coinOfferedRule =
    "You help run a D&D storybook game. You read what the player wrote and what came of it, and say whether somebody parts with coin of their own, or still has it at the end."

let coinOfferedQuestion (payer: Character) (gold: int) (input: string) (told: string) (order: string list) =
    let options =
        Map
            [ "GONE",
              $"{payer.Name} parts with it: somebody takes it or is given it, even with bad grace; it pays for what they hire, buy or are let do, also at a higher price than they hoped; or it is lost, thrown or left behind"
              "KEEP",
              $"{payer.Name} still has it at the end: the one it is offered to does not want it, scorns it or refuses it, so that it buys nothing; or {payer.Name} never parts with it"
              "UNCLEAR", "it does not say" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield $"What happened: {told}"
          yield
              $"{payer.Name} is in the party and had {Gold.words payer.Purse}. The question is about {Gold.words gold} of it."
          yield "Where is that coin at the end of what happened?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Coin paid, a thing on the shelf named, and nothing got (#586, Core/ShopSlip.fs): do the words buy it? YES and NO in this order.
let owedRule =
    "You help run a D&D storybook game. You read what the player wrote and say whether somebody buys a thing at a shop."

let owedQuestion (owed: ShopSlip.Owed) (input: string) (order: string list) =
    let goods = owed.Item.Name

    let options =
        Map
            [ "YES", $"{owed.Payer.Name} buys the {goods}, for anybody, at whatever price: it is handed over now"
              "NO",
              $"the gold is for something else (work, care, news, a gift, another thing), or {owed.Payer.Name} only asks, looks, offers or orders it for later" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield
              $"{owed.Keeper.Name} keeps a shop and has the {goods} for sale. {owed.Payer.Name} pays {Gold.words owed.Gold}."
          yield $"Do the player's words buy the {goods}?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Coin that a hero gives, and the answer has nobody get it (#586): does what it tells have this person take it? YES and NO in this order.
let coinTakenRule =
    "You help run a D&D storybook game. You read what happens on a page and say whether somebody has a coin at its end."

let coinTakenQuestion (payer: Character) (taker: Character) (gold: int) (told: string) (order: string list) =
    let options =
        Map
            [ "YES", $"{taker.Name} takes it, is handed it, catches it, pockets it or has it in hand"
              "NO",
              $"{taker.Name} refuses it or gives it back, somebody else gets it, it lies somewhere, or it is not told" ]

    String.Join(
        "\n",
        [ yield $"What happens: {told}"
          yield $"{payer.Name} parts with {Gold.words gold}. Does {taker.Name} have it at the end?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Do the player's words hand a quest's own thing over (#587, Core/QuestTerms.fs)?
let goodsRule =
    "You help run a D&D storybook game. The heroes hold a thing that a quest asks for. You read the last page and what the player wrote, and say whether they hand it over now."

let goodsOrders = [ QuestTerms.answers; List.rev QuestTerms.answers ]

let goodsQuestion (held: QuestTerms.Held) (last: string) (input: string) (order: string list) =
    let item, holder, taker = held.Item.Name, held.Holder.Name, held.Giver.Name

    let options =
        Map
            [ "HAND",
              $"they hand the {item} to {taker}, by whatever name they call it, or bring it out and claim the reward, or offer it for the reward, even if they want to see the gold first, or say yes to {taker} who asks for it"
              "KEEP",
              $"they keep the {item} for now: they only speak of it, ask something about it, ask for a part of the reward ahead, put it off, say that it is lost or not here, or do something else" ]

    String.Join(
        "\n",
        [ yield $"Quest: {held.Quest.Goal}"
          yield $"Last page: {last}"
          yield $"{holder} is in the party and holds the {item}. {taker} is not in the party, and is here."
          yield $"The player wrote: {input}"
          yield $"What do they do with the {item}?"
          yield! optionLines options order
          yield oneWord order ]
    )


/// Is a quest met only once its giver has the thing (#602)? Asked when somebody else has it.
let wantedRule =
    "You help run a D&D storybook game. You read a quest's goal and say what it asks the heroes to do with a thing."

let wantedQuestion (astray: QuestTerms.Astray) (order: string list) =
    let item, giver = astray.Item.Name, astray.Giver.Name

    let options =
        Map
            [ "YES", $"to bring, return or give the {item} to {giver}"
              "NO",
              $"anything else: to find it or learn who has it, to sell it, to use it, to be rid of it, or to give it to somebody other than {giver}" ]

    String.Join(
        "\n",
        [ yield $"Quest: {astray.Quest.Goal}"
          yield $"Does the quest ask the heroes to get the {item} into {giver}'s hands?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Do the words part with the gold that the heroes have just been given (#603, Core/Rules/TakenBack.fs)? `sums`: each hero's charge.
let spentRule =
    "You help run a D&D storybook game. The heroes have just been paid. You read the last page and what the player wrote, and say whether they part with gold now."

let spentQuestion (sums: string) (last: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES",
              "they pay for anything (a thing, a bed, a meal, a service, a debt, a fee, a bet), or give gold away, share it out, refuse it or hand it back"
              "NO",
              "they ask for their pay, take it, hand over what they are paid for, or do something that costs no gold" ]

    String.Join(
        "\n",
        [ yield $"Last page: {last}"
          yield $"Paid to the heroes: {sums}."
          yield $"The player wrote: {input}"
          yield "Do the heroes part with any gold here?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Does a foe stand in the way of a rest (#587, Core/Rules/RestBeside.fs)?
let restFoeRule =
    "You help run a D&D storybook game. The heroes want to rest. You read the last page and what the player wrote, and say whether an enemy stands there who would attack them as they lie down."

let restFoeQuestion (foe: Character) (narration: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES",
              $"as the page ends, {foe.Name} is an enemy facing the party or close by it, and the player's words neither deal with {foe.Name} nor take the party away"
              "NO",
              $"anything else: {foe.Name} is gone, far off, beaten, busy or no threat, or the heroes drive {foe.Name} off, hide, shut {foe.Name} out or go somewhere else first" ]

    String.Join(
        "\n",
        [ yield $"Last page: {narration}"
          yield $"Enemy: {foe.Name} ({foe.Concept})"
          yield $"The player wrote: {input}"
          yield $"Does {foe.Name} stand in the way of the rest?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// Does anything heal this hero (#587, Core/Rules/FirstAid.fs)?
let healRule =
    "You help run a D&D storybook game. Hit points come back by a potion, a salve, magic, a healer's care, good food or some power of the place. You read what happened and say whether anything of the kind heals a hero."

let healOrders = [ FirstAid.answers; List.rev FirstAid.answers ]

let healQuestion (hero: string) (reason: string) (input: string) (order: string list) =
    let options =
        Map
            [ "THING",
              $"something or somebody heals {hero}: a remedy, food or drink, magic, a healer, a god, a power of the place"
              "NONE",
              $"nothing does: {hero} only takes a breath, rests a moment, binds the wound or finds the will, or is simply said to be better" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield $"The game wants to give {hero} hit points back, for this reason: {reason}"
          yield $"What heals {hero}?"
          yield! optionLines options order
          yield oneWord order ]
    )

/// The speaker question (#46, docs/design/npc-voices.md): who speaks one quoted line of a finished page, so the voice
/// can read it as that person. Asked of each quote in both option orders.
let speakerRule =
    "You help read a storybook aloud. You read one page and say who speaks one quoted line of it."

/// Each person by their number (Speakers.words) with their look, then 0.
let speakerOptions (words: (string * Character option) list) =
    words
    |> List.map (fun (word, person) ->
        match person with
        | Some person -> word, $"{person.Name}, {person.Visual}"
        | None -> word, "someone else, a voice the page does not name, or nobody")

let speakerQuestion (narration: string) (line: string) (order: (string * string) list) =
    let lines, words = rulingLines order
    $"The page:\n{narration}\n\nWho speaks the line {line} on this page?\n{lines}\nAnswer with one number: {words}."

// ---------- A deal that is done (#328, docs/design/trade-1b.md, question B) ----------

/// Asked only on the page after a deal at the counter, when the answer moves coin or goods between the party and that
/// trader (Core/DealTalk.fs), from the player's words alone: the beat is the Resolver's, and tells its own charge.
let dealRule =
    "You help run a D&D storybook game. The party has just settled a deal with a trader: the coin and the goods have changed hands. The story has not told it yet, so the player may now act that same deal out, as if it happens now. You read what the player wrote next and say whether it adds another trade or only tells of the settled one."

let dealOrders = [ DealTalk.answers; List.rev DealTalk.answers ]

/// `deals`: each trader's name, and the deal in the ledger's words.
let dealQuestion (deals: (string * string) list) (input: string) (order: string list) =
    let options =
        Map
            [ "NEW",
              "a further trade: the party buys, sells, swaps or gives back something now, even if it is more of the same goods"
              "ENDED",
              "only the finished deal: paying for it, taking, handing over, using or admiring its goods, or thanking for it"
              "OTHER", "something else: coin or goods for another reason, or no trade at all" ]

    [ for trader, deal in deals do
          $"Settled before this, with {trader}: {deal}"
      $"The player now wrote: {input}"
      "What do the player's words tell of?"
      yield! optionLines options order
      oneWord order ]
    |> String.concat "\n"

// ---------- A reward that is paid (#430, docs/design/paid-twice.md) ----------

// ---------- Is a potion wanted (#585, docs/design/potion-kept.md) ----------

let potionRule =
    "You help run a D&D storybook game. The heroes hold a healing potion. It works only once, so it is used only when the player wants that. You read what the player wrote and say whether they want it used now."

/// `hurt`: the hero it would heal; `before`: the last page.
let potionQuestion (hurt: string) (before: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES",
              $"the player has a hero use the potion, or heal {hurt}, or save {hurt} by any means; or tells or asks a hero to do that; or says yes to it"
              "NO",
              $"none of that: {hurt} is said to be well or gets up by themselves, or calls for help and nobody in the words answers, or the heroes wait, watch, rest, talk, bind the wound or do something else" ]

    [ if before <> "" then
          $"The page before: {before}"
      $"The player now wrote for the heroes: {input}"
      $"Does the player want the healing potion used on {hurt} now?"
      yield! optionLines options order
      oneWord order ]
    |> String.concat "\n"

/// Asked when somebody here has paid the heroes and the answer brings them coin again, from the player's words alone.
let paidRule =
    "You help run a D&D storybook game. The heroes have already been paid a reward: the coin is in their purses. The player may not know that, and may ask for it, or act it out as if it happens now. You read what the player wrote next and say whether it is about that same reward or about something else."

let paidOrders = [ PaidAgain.answers; List.rev PaidAgain.answers ]

/// `payments`: who paid, how much, and what for.
let paidQuestion (payments: (string * int * string) list) (input: string) (order: string list) =
    let options =
        Map
            [ "NEW",
              "anything else: another reward or debt, one that somebody else owes, a higher reward, a gift, a loan, a price for something sold, other work, coin that is found, or got by a trick or by force, coin that the heroes spend, give away or give back, or no coin at all"
              "ENDED",
              "only that same reward: asking for it, claiming it, asking where it is, taking, counting, sharing or thanking for it" ]

    [ for name, gold, reason in payments do
          $"Already paid by {name}: {gold} gold, for: {reason}"
      $"The player now wrote: {input}"
      "What do the player's words tell of?"
      yield! optionLines options order
      oneWord order ]
    |> String.concat "\n"

// ---------- Is a promise a price (#287, docs/design/ask-or-pay.md) ----------

/// Asked of a promise of coin to the party: is it a price the party would pay?
let whoRule = "You help run a D&D storybook game. You read what happened and say who would pay whom."

/// `beat`: with the person's own words.
let whoQuestion (name: string) (input: string) (beat: string) (reason: string) (order: string list) =
    let options =
        Map
            [ "YES",
              $"it is a price, a fee, a fare or a wage that {name} wants from the heroes, for something {name} or their people would do, tell, lend or sell"
              "NO",
              $"{name} would pay the heroes: a reward, a wage, a share, help with their costs, or a price for something the heroes do, bring, find or sell. Also NO when the words do not say" ]

    [ $"The player wrote for the heroes: {input}"
      $"What happened: {beat}"
      $"A payment was noted down, for: {reason}"
      "Would the heroes be the ones to pay this?"
      yield! optionLines options order
      oneWord order ]
    |> String.concat "\n"

// ---------- Did they ask for paid care (#585, docs/design/unasked.md) ----------

let careRule =
    "You help run a D&D storybook game. You read what the player wrote and say whether it asks for something."

/// `before`: how the last page ended, for a player who says yes to an offer.
let careQuestion (healer: string) (patient: string) (before: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES",
              $"the words ask for help with a wound, for healing or for a healer, pay for it, or say yes to an offer of it"
              "NO", "the words are about something else, or a hero looks after the wound without help" ]

    [ if before <> "" then
          $"The page before: {before}"
      $"The player wrote for the heroes: {input}"
      $"{healer}, who is no hero, could now look after {patient}'s wound and take a gold piece for it. Do the player's words ask for that?"
      yield! optionLines options order
      oneWord order ]
    |> String.concat "\n"

/// The same when this healer has just tended the wound for coin (#617, docs/design/care-again.md): the page before tells of that care, and
/// read alone it makes every line about the healer a yes.
let careAgainQuestion (healer: string) (patient: string) (before: string) (input: string) (order: string list) =
    let options =
        Map
            [ "YES",
              $"the words ask for more care or healing, give {healer} another coin, or say yes to a new offer of care"
              "NO", "the words are about something else: thanks, food or drink, rest, talk, or what the heroes do next" ]

    [ $"The page before: {before}"
      $"{healer}, who is no hero, has already looked after {patient}'s wound and has been paid for it."
      $"The player now wrote for the heroes: {input}"
      $"Do the player's words ask {healer} to look after a wound once more, for another gold piece?"
      yield! optionLines options order
      oneWord order ]
    |> String.concat "\n"

// ---------- What a person sells (#328, docs/design/trade-1b.md) ----------
// Asked once about each new person, in the plot step. Two orders, as ever; verdict in Core (Trade.wares).

let shopRule =
    "You help run a D&D storybook game. You read who a person is and say what goods they sell to customers as their own trade. Someone who only guards, robs, buys from or is related to a shop or its keeper sells NOTHING, and so does someone who gave the trade up."

let private shopOptions =
    Map
        [ "GENERAL",
          "everyday goods or travellers' supplies, as a general store, a chandler, a pedlar or a pawnbroker does"
          "SMITH", "weapons or armour"
          "APOTHECARY", "potions, remedies, herbs or poisons"
          "INN", "food, drink or a bed for the night"
          "NOTHING", "no goods, or only goods of another kind" ]

let shopOrders =
    let words = Trade.waresWords |> List.map fst
    [ words; List.rev words ]

let shopQuestion (name: string) (concept: string) (description: string) (place: string) (order: string list) =
    [ $"Person: {name}, {concept}."
      if description <> "" then
          $"Seen: {description}"
      $"Place: {place}"
      $"What does {name} sell as their trade?"
      yield! optionLines shopOptions order
      oneWord order ]
    |> String.concat "\n"
