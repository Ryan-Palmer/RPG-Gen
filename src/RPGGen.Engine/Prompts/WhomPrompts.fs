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
        $"{world.Characters[id].Name}: the page shows this enemy with the heroes now, close enough to fight, perhaps in other words"
    | NewPerson ->
        "a person who is an enemy and is with the heroes now, close enough to fight, as the page tells; nobody whom the lists name"
    | NewCreature ->
        "a beast, a monster or anything else that lives or walks, and is with the heroes now, close enough to fight, as the page tells; nothing that the lists name"
    | SomebodyHere -> "one of the heroes, or somebody else who is here by the list"
    | NoEnemyHere ->
        "no enemy who is with them now: a thing, a part of the place, the air, a noise or a shadow, a warning, a dead body, or somebody who has gone, is far off, is behind a door or is only heard"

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
    let here = World.present world |> List.filter (fun person -> not (person.Tags.Contains "hidden"))
    let listed people = people |> List.map described |> String.concat "; "

    let others = here |> List.filter (isHero >> not) |> List.filter (fun person -> person.Life <> Dead)

    [ yield $"THE PAGE:\n{page}"
      yield $"\nTHE PLAYER WRITES: {input}"
      yield! blows |> List.map (fun blow -> $"The blow: {world.Characters[blow.Actor].Name}: {blow.Intent}")
      yield $"""The heroes: {here |> List.filter isHero |> List.map _.Name |> String.concat ", "}."""
      yield
          if others.IsEmpty then
              "By the game's list nobody else is here."
          else
              $"Also here, by the game's list, and no enemies: {listed others}."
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
