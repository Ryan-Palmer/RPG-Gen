/// The prompts of the addressed person's turn (#253, docs/design/npc-agents.md): who must answer the party, that
/// person's own answer, and the notes that carry it to the Resolver and the Narrator. No example phrasings
/// (docs/holly-lessons.md: quoted phrasings become stock phrases).
module RPGGen.Engine.NpcPrompts

open System
open RPGGen.Core

// ---------- Who must answer (§3) ----------

/// The answer for "nobody answers".
let nobody = "nobody"

let speaker =
    """You help run a D&D 5e storybook game. The players have just acted. Say who must answer them now: one of the
people listed, by id, or nobody.
Someone must answer when the players speak to them, ask, bargain with, pay, threaten or plead with them, or when the
player's words say what that person does or says.
Answer nobody when the players speak only among themselves or act only on places and things, and no one listed is
spoken to or written about."""

let private personLine (person: Character) = $"- {Id.character person.Id}: {person.Name}, {person.Visual}"

let speakerUser (world: World) (input: string) (actions: PlannedAction list) (people: Character list) =
    let deeds = actions |> List.map (fun action -> $"- {Slice.name world action.Actor}: {action.Intent}")

    let lines = people |> List.map personLine

    $"""THE PLAYER WRITES:
{input}

WHAT THE PARTY DOES:
{String.Join("\n", deeds)}

PEOPLE HERE:
{String.Join("\n", lines)}

Who must answer the party now? Answer with an id, or {nobody}."""

// ---------- The person's own answer (§4) ----------

let npc =
    """You play one person in a D&D 5e storybook, and only that person. You are not the storyteller, and you never speak
for anyone else.
The party has just spoken to you or acted toward you. Decide how you answer from who you are, what you want, what you
hide and what you know. You know only what is written here: what you saw and what you were told.
Stance: agree (you do what they ask), refuse, bargain (you want something first), deflect (you avoid the question),
lie (you say what you know is false), threaten, or flee (you leave now).
Offer: only when you choose to give or promise something now: an item you hold, a reward you promise, or a promise of
yours that you now pay. Leave it out otherwise.
Says: what you say aloud now, one to three sentences, in your own voice. Words only: no actions, no narration, no
quotation marks. Never say aloud what you hide unless you choose to give it away.
A roll the party won against you means their try worked on you, as far as fits who you are."""

/// What the person's call reads (§4 table): the scene, who it is, what it wants and hides, what it saw and was told,
/// its own earlier lines, and what the party did now.
type NpcView =
    { Person: Character
      Agenda: string option
      Wants: string option
      Hides: string option
      Seen: string list
      Said: (string * Stance * string) list }

let npcUser (world: World) (view: NpcView) (input: string) (actions: PlannedAction list) (rollText: string) =
    let person = view.Person
    let here = world.Locations[world.PartyLocation]

    let others =
        PlayersView.present world
        |> List.filter (fun other -> other.Id <> person.Id)
        |> List.map (fun other -> $"- {other.Name}, {other.Visual}")

    let held =
        World.itemsHeldBy person.Id world
        |> List.filter (fun item -> not (item.Tags.Contains "destroyed"))
        |> List.map (fun item -> $"{item.Name} [{Id.item item.Id}]")

    let carrying = if held.IsEmpty then "nothing of note" else String.Join(", ", held)

    let wants =
        [ yield! Option.toList view.Agenda; yield! Option.toList view.Wants ]
        |> function
            | [] -> "nothing beyond your daily life"
            | aims -> String.Join("; ", aims)

    let hides =
        view.Hides
        |> Option.map (fun role -> $"\n\nWHAT YOU HIDE (who you are to this story; never say it outright):\n{role}")
        |> Option.defaultValue ""

    let seen =
        if view.Seen.IsEmpty then
            "nothing yet: you have only just met them"
        else
            String.Join("\n", view.Seen |> List.map (fun line -> "- " + line))

    let said =
        if view.Said.IsEmpty then
            ""
        else
            let lines =
                view.Said
                |> List.map (fun (words, stance, line) ->
                    let stance = (string stance).ToLowerInvariant()
                    $"- They said: {words}\n  You ({stance}): {line}")

            "\n\nWHAT YOU HAVE SAID TO THEM BEFORE:\n" + String.Join("\n", lines)

    let deeds = actions |> List.map (fun action -> $"- {Slice.name world action.Actor}: {action.Intent}")

    $"""YOU ARE {person.Name}: {person.Concept}. {person.Description}
Your attitude toward the party: {person.Attitude}. You carry: {carrying}. Your coin: {person.Gold} cp.

WHAT YOU WANT:
{wants}{hides}

WHERE YOU ARE: {here.Name}. {here.Description}
Also here:
{String.Join("\n", others)}

WHAT YOU HAVE SEEN OF THEM:
{seen}{said}

WHAT THE PLAYERS WRITE NOW:
{input}

WHAT THEY DO:
{String.Join("\n", deeds)}

THE DICE:
{rollText}

Answer them as {person.Name}."""

// ---------- The notes that carry the answer (§6, §8) ----------

/// The mark the Narrator writes where the line goes; code puts the line there.
let lineMark = "<<LINE>>"

let private stanceWord (stance: Stance) = (string stance).ToLowerInvariant()

/// The Resolver's note (§8): the answer, its stance, and the offer as an op. Empty when nobody spoke.
let resolverNote (world: World) (spoken: SpokenLine option) =
    match spoken with
    | None -> ""
    | Some line ->
        let name = Slice.name world line.Speaker

        let extra =
            [ match line.Stance with
              | Stance.Lie -> $"{name}'s words are false. Never record them as fact or lore."
              | Stance.Flee -> $"{name} leaves now: move {name} away from the party."
              | _ -> ()
              match line.Offered with
              | Some op ->
                  $"{name}'s offer, as an op: {Json.serialize op}. Include it as written only if the page carries it out (the party accepts it, or it is a gift); otherwise leave it out."
              | None -> () ]

        let extraText = if extra.IsEmpty then "" else "\n" + String.Join("\n", extra)

        $"\n\nTHE PERSON ADDRESSED ANSWERS (this line will be in the page word for word; your beat must agree with it):\n{name} [{Id.character line.Speaker}], stance {stanceWord line.Stance}: \"{line.Says}\"{extraText}"

/// The Narrator's note (§6): the speaker's name and where the line goes, never its stance or offer.
let narratorNote (world: World) (spoken: SpokenLine option) =
    match spoken with
    | None -> ""
    | Some line ->
        let name = Slice.name world line.Speaker

        $"\n\nTHEY SAY: {name} speaks one line, already written. Put the mark {lineMark} once in your text where {name} says it, as its own sentence; code puts {name}'s exact words there in quotation marks. Do not write {name}'s words yourself."
