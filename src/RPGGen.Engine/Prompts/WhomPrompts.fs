/// The words of the question whom a blow is at when the log finds nobody (docs/design/real-monsters.md, section 6).
/// Core/WhomBlow.fs says when it is asked and what an answer does.
module RPGGen.Engine.WhomPrompts

open RPGGen.Core
open RPGGen.Core.WhomBlow

let rule =
    "You help run a D&D 5e storybook game. A hero strikes, shoots or casts, and the game does not know at whom. You say whom, by the page that the heroes have just read and by what the player writes."

let private described (person: Character) =
    if System.String.IsNullOrWhiteSpace person.Visual then
        person.Name
    else
        $"{person.Name} ({person.Visual.TrimEnd '.'})"

let private option (world: World) =
    function
    | Known id ->
        $"{world.Characters[id].Name}: the page shows this enemy with the heroes now, close enough to fight and with nothing shut between them, perhaps in other words"
    | NewPerson ->
        "a person who attacks or threatens the heroes and is with them now, close enough to fight, as the page tells; nobody whom the other answers name"
    | NewCreature ->
        "a beast, a monster or anything else that walks, which attacks or threatens the heroes and is with them now, close enough to fight, as the page tells; nothing that the other answers name"
    | Bystander id -> $"{described world.Characters[id]}, who is here; the words may call them something else"
    | AHero -> "one of the heroes"
    | EnemyElsewhere ->
        "an enemy who is not with them: only heard, far off, gone, or behind a door, under a hatch or in the next room"
    | NoEnemy ->
        "no enemy at all: a thing, a part of the place, the air, a noise, a shadow, a guess, a dead body, or an animal that does them no harm"

let question
    (world: World)
    (known: Character list)
    (page: string)
    (input: string)
    (blows: PlannedAction list)
    (order: Whom list)
    =
    let letters = Creatures.letters order.Length
    let isHero (person: Character) = List.contains person.Id world.Party
    let listed people = people |> List.map described |> String.concat "; "

    [ yield $"THE PAGE:\n{page}"
      yield $"\nTHE PLAYER WRITES: {input}"
      yield! blows |> List.map (fun blow -> $"The blow: {world.Characters[blow.Actor].Name}: {blow.Intent}")
      yield $"""The heroes: {World.present world |> List.filter isHero |> List.map _.Name |> String.concat ", "}."""
      if not known.IsEmpty then
          yield $"Enemies somewhere near by, by the game's list: {listed known}."
      yield "Whom is the blow at?"
      yield! List.zip letters order |> List.map (fun (letter, whom) -> $"{letter}: {option world whom}")
      yield $"""Answer with one letter: {String.concat ", " letters}.""" ]
    |> String.concat "\n"

/// The call that copies the new creature's name from the page.
let namer =
    """You help run a D&D 5e storybook game. The heroes strike at a creature or a person that a page tells of. You give it a short name.
Name: two to four words copied from the page or from the player's words: what it is, and one thing that marks it. No name of anybody else.
Pronouns: as the page calls it; It for a beast or a thing."""

let namerUser (page: string) (input: string) (blows: PlannedAction list) =
    let told = blows |> List.map _.Intent |> String.concat "\n"
    $"THE PAGE:\n{page}\n\nTHE PLAYER WRITES:\n{input}\n\nTHE BLOW:\n{told}\n\nWhat is the one that they strike at?"
