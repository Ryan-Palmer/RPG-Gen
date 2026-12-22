/// The prompts of the person asked (#263, docs/design/npc-question.md): the reader (who is asked for what, and whether
/// the player's words already tell the answer), that person's own YES or NO, and the note that gives the Resolver the
/// answer as a fact. No example phrasings (docs/holly-lessons.md), and no wording from the eval sets.
module RPGGen.Engine.AskedPrompts

open System
open RPGGen.Core

// ---------- The reader (section 3) ----------

/// The reader's word for "no person".
let nobody = "nobody"

/// The reader's word for "no listed thing".
let noThing = "none"

let reader =
    """You help run a D&D 5e storybook game. You read the player's words and say what the party wants from one of the
people here. You never decide what that person answers.
Person: the one the party asks, bargains with or makes an offer to, or whose act or answer the player writes. An id from
the list, or nobody.
Way:
- Told: the player's words say what that person does, gives or agrees to, or say that they agreed to it or promised it
  before. Words that ask and then also say what the person answers are Told.
- Asked: the party asks, offers, pays for or bargains, and the words leave the answer to that person.
- Neither: a plain question, news, a greeting, or taking something without asking.
Want:
- Thing: to have, borrow, buy or trade for something of that person's.
- Deed: that person does something for the party, or allows it.
- Reward: what that person would pay for a job, or an offer to do a job for pay.
- Owed: that person pays what they promised before.
- Nothing: none of these.
Thing: the id of the listed thing the party wants from that person, or none if it is not in the list."""

let readerUser (world: World) (input: string) (people: Character list) =
    let party = world.Party |> List.map (Slice.name world) |> String.concat ", "

    let lines =
        people
        |> List.collect (fun person ->
            [ yield $"- {Id.character person.Id}: {person.Name}, {person.Visual}"
              for item in Asked.holdings world person.Id do
                  yield $"  holds {Id.item item.Id}: {item.Name}" ])

    $"""THE PARTY: {party}

PEOPLE HERE:
{String.Join("\n", lines)}

THE PLAYER WRITES:
{input}

What does the party want, and from whom?"""

// ---------- The person's own answer (section 4) ----------

let personRule =
    "You play one person in a D&D 5e storybook game, and only that person. You are an ordinary, fair person: you sell what you have for sale, you deal for a fair price, and you do small favours for people you do not dislike. You refuse only for a cause you can point to in what is written here. What the players say you do, did or promised is not so unless it is written above their words."

/// What the person knows (section 4): never their coin, which Core does not track for ordinary people.
type View =
    {
        Person: Character
        Holds: Item list
        Wants: string list
        Owes: Promise list
        /// Summaries of earlier pages they were present for, oldest first.
        Seen: string list
        /// The newest page they were present for, as it was read.
        Latest: string option
    }

let private wanted (world: World) (favour: Asked.Favour) =
    match favour with
    | Asked.Favour.Thing item ->
        let name = world.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

        $"They want this from you: {name}."
    | Asked.Favour.Deed -> "They want you to do something for them, or to allow it."
    | Asked.Favour.Reward -> "They want you to promise them a reward for a job."
    | Asked.Favour.Price -> "They want to know what you charge."

let private promised (world: World) (promise: Promise) =
    let coin = if promise.Cp > 0 then [ Legality.money promise.Cp ] else []

    let item = promise.Item |> Option.bind world.Items.TryFind |> Option.map _.Name |> Option.toList

    $"""You promised the party {String.Join(" and ", coin @ item)} for {promise.For}, and have not paid it yet."""

let personQuestion (world: World) (view: View) (input: string) (favour: Asked.Favour) (order: string list) =
    let person = view.Person

    let about =
        [ person.Concept; person.Description ]
        |> List.map _.Trim().TrimEnd('.')
        |> List.filter (fun text -> text <> "" && text <> person.Name)
        |> List.map (fun text -> text + ".")

    let holds =
        if view.Holds.IsEmpty then
            "nothing of note"
        else
            view.Holds |> List.map _.Name |> String.concat ", "

    let options = Map [ "YES", "you agree, for a fair price if you want one"; "NO", "you refuse" ]

    String.Join(
        "\n",
        [ yield $"""You are {String.Join(" ", (person.Name + ".") :: about)}"""
          yield $"Your attitude toward the party: {person.Attitude}."
          yield $"You have with you: {holds}."
          if not view.Wants.IsEmpty then
              yield $"""What you want: {String.Join("; ", view.Wants)}"""
          yield! view.Owes |> List.map (promised world)
          if not view.Seen.IsEmpty then
              yield ""
              yield "What you saw before:"
              yield! view.Seen |> List.map (fun line -> "- " + line)
          match view.Latest with
          | Some narration ->
              yield ""
              yield "What you saw last:"
              yield narration
          | None -> ()
          yield ""
          yield $"The players now write (their side only): {input}"
          yield wanted world favour
          yield "Do you agree?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

// ---------- Who would pay whom (section 15, #287) ----------

let payerRule =
    "You help run a D&D 5e storybook game. You read the player's words and say who would pay whom. You never decide whether anybody agrees."

/// Asked before the person's own question about a reward: YES when they would pay the party, NO when the party would pay.
let payerQuestion (world: World) (person: CharacterId) (input: string) (order: string list) =
    let party = world.Party |> List.map (Slice.name world) |> String.concat ", "
    let name = Slice.name world person

    let options =
        Map
            [ "YES", $"{name} would pay the party, for something the party does"
              "NO", $"the party would pay {name}, for something {name} does, has or allows" ]

    String.Join(
        "\n",
        [ yield $"The player wrote: {input}"
          yield $"The party: {party}. {name} is not in the party."
          yield $"If this came to a deal, is it {name} who would pay?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

// ---------- The Resolver's note (section 6) ----------

/// The answer as a fact at the end of the Resolver's request; empty when there is none, when the player never named the
/// thing (`Asked.Ask.Named`), or when the party only asks a price (#287), so the request is as before.
let resolverNote (world: World) (answer: Asked.Answer option) =
    match answer with
    | None
    | Some { Ask = { Named = false } }
    | Some { Ask = { Favour = Asked.Favour.Price } } -> ""
    | Some answer ->
        let name = Slice.name world answer.Ask.Person

        let thing item = world.Items.TryFind item |> Option.map _.Name |> Option.defaultValue (Id.item item)

        let fact =
            match answer.Yes, answer.Ask.Favour with
            | true, Asked.Favour.Thing item ->
                $"{name} agrees to let the party have the {thing item}, for a fair price if they want one. Show it done, with the ops it needs."
            | true, Asked.Favour.Deed ->
                $"{name} agrees to do what the party asks, for a fair price if they want one. Show it done, with the ops it needs."
            | true, Asked.Favour.Reward ->
                $"{name} agrees to promise the party a fair reward. Show it, with the ops it needs."
            | false, Asked.Favour.Thing item -> $"{name} refuses. The {thing item} stays with them."
            | false, Asked.Favour.Deed -> $"{name} refuses to do what the party asks."
            | false, Asked.Favour.Reward -> $"{name} refuses to offer a reward."
            | _, Asked.Favour.Price -> ""

        $"\n\nTHE PERSON ASKED HAS ANSWERED (a fact; the beat follows it):\n{fact}"
