/// The words of the creature questions (#406, docs/design/more-creatures.md section 7). Core/Creatures.fs decides whom
/// they are asked about and what an answer does.
module RPGGen.Engine.CreaturePrompts

open System
open RPGGen.Core
open RPGGen.Core.Creatures

let rule =
    "You help run a D&D storybook game. You read a short description of someone or something new in the story and say what it is. Go by what the description shows. A name is often only a mood: a \"Shadow Stalker\" with a wolf's fur and teeth is a wolf, and a \"Rat\" in a coat is a person."

let private kindText (kind: Kind) =
    match kind with
    | Kind.Person ->
        "a person: a human, dwarf, elf or the like, of any trade, hooded, wounded or a crowd of them, and nothing unnatural about the body"
    | Kind.Animal -> "an animal, fish, insect or crawling thing, of any size, however strange"
    | Kind.Dead -> "the dead that walk: bones, a rotting or drowned corpse that moves, a ghost, a living shadow"
    | Kind.Made -> "a made thing that moves: empty armour, a statue, a machine"
    | Kind.Monster ->
        "another creature of the tales: a goblin, kobold, giant, troll, dragon or slime, a being half person and half beast, a tree spirit, a hag"
    | Kind.Unknown -> "a thing that is not alive, or the description does not show which of these it is"

let creatureText (word: string) =
    match word with
    | "wolf" -> "a wolf"
    | "great-wolf" -> "a monstrous wolf, far larger than a true one"
    | "frost-wolf" -> "a great white wolf of ice, with freezing breath"
    | "dog" -> "a dog or hound"
    | "bear" -> "a bear, or a big heavy furred beast like one"
    | "white-bear" -> "a polar bear, or any white or pale bear of the snow"
    | "rat" -> "a large rat, or a few"
    | "rats" -> "a swarm of many small rats"
    | "crab" -> "a crab or lobster"
    | "octopus" -> "an octopus or squid, or a thing of tentacles"
    | "shark" -> "a shark"
    | "crocodile" -> "a crocodile"
    | "spider" -> "a spider"
    | "centipede" -> "a centipede, or a crawling thing with very many legs"
    | "snake" -> "a snake"
    | "skeleton" -> "a skeleton: mostly bare bone"
    | "zombie" -> "a zombie: a corpse with its flesh, slow, rotting or drowned"
    | "ghoul" -> "a ghoul: a lean, quick, hungry eater of the dead, with claws or fangs"
    | "wight" -> "a dead warrior or lord who still thinks and commands"
    | "ghost" -> "a ghost: a see-through person"
    | "shadow" -> "a living shadow: darkness that moves, with no body"
    | "armour" -> "an empty suit of armour that moves"
    | "gargoyle" -> "a gargoyle: a winged or beast-like figure of stone"
    | "guardian" -> "a large machine, or a golem of metal or stone"
    | "goblin" -> "a goblin, or a small, mean, green or grey creature like one"
    | "goblin-chief" -> "a goblin chief, bigger or better armed than the rest"
    | "kobold" -> "a kobold: a small, scaly, dragon-like creature on two legs"
    | "ogre" -> "an ogre: a hulking, stupid brute, a head or two above a man"
    | "troll" -> "a troll: tall, gangling and long-armed, green-skinned and clawed, with wounds that close"
    | "giant" -> "a giant: a person's shape, but towering far above any man; a hill giant or its kin"
    | "harpy" -> "a harpy: a woman with a bird's wings and claws"
    | "merfolk" -> "one of the merfolk: a person with a fish's tail"
    | "dryad" -> "a dryad: a tree spirit in a person's shape, of bark and leaves"
    | "hag" -> "a hag: a wicked fey crone with claws and green or warty skin"
    | "griffon" -> "a griffon: an eagle's head and wings on a lion's body"
    | "owlbear" -> "an owlbear: a bear with an owl's beak and feathers"
    | "ooze" -> "an ooze: living slime or sludge, with no bones"
    | "dragon" -> "a dragon"
    | other -> failwith $"no words for the creature '{other}'"

/// Name, concept and look as the Resolver wrote them. A concept that is only a stat block's key would answer for it.
let private described (name: string) (concept: string) (look: string) =
    let isKey = (Srd.tryStatBlock (Slug.ofName concept)).IsSome

    [ $"Name: {name}"
      if not (isKey || String.IsNullOrWhiteSpace concept) then
          $"Who or what: {concept}"
      // The plan's creatures have none yet.
      if not (String.IsNullOrWhiteSpace look) then
          $"Look: {look}" ]
    |> String.concat "\n"

let private question text ask options =
    let letters = letters (List.length options)

    let lines =
        List.zip letters options
        |> List.map (fun (letter, option) -> $"{letter}: {option}")
        |> String.concat "\n"

    $"""{text}

{ask}
{lines}
Answer with one letter: {String.concat ", " letters}."""

/// The first question, its kinds in this order.
let kindQuestion name concept look (order: Kind list) =
    question (described name concept look) "What is this?" (order |> List.map kindText)

/// The second, the creatures of one kind in this order; None: none of these.
let creatureQuestion name concept look (order: Creature option list) =
    question
        (described name concept look)
        "Which of these is it?"
        (order
         |> List.map (fun creature ->
             match creature with
             | Some creature -> creatureText creature.Word
             | None -> "none of these, or the description does not show which"))
