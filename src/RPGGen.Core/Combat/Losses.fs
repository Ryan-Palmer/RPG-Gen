/// What a round took from the fight, and whether the page says so (#400, docs/design/round-pages.md): a hero or a foe who
/// fell, died, gave up or ran. Code reads the page for each; it cannot tell a page that says something false.
module RPGGen.Core.Losses

open System.Text.RegularExpressions

type Loss =
    | Fell
    | Died
    | Yielded
    | Fled

/// The losses of a round: `before` and `after` are the worlds around it and `events` the page's. In the fight's order; one
/// for each combatant, as they are at the page's end.
let ofRound (before: World) (after: World) (fight: Combat) (events: Event list) : (Character * Loss) list =
    let life (world: World) id = world.Characters.TryFind id |> Option.map _.Life

    let left id =
        events
        |> List.tryPick (function
            | CombatantLeft(who, how) when who = id -> Some how
            | _ -> None)

    let gaveUp id =
        events
        |> List.exists (function
            | AttitudeChanged(who, attitude) when who = id -> attitude <> Hostile
            | _ -> false)
        && after.Characters.TryFind id |> Option.exists (fun character -> character.Attitude <> Hostile)

    fight.Order
    |> List.choose (fun combatant ->
        let id = combatant.Id

        let loss =
            match life before id, life after id, left id with
            | Some Dead, _, _ -> None
            | _, Some Dead, _ -> Some Died
            | Some Alive, Some Down, _ -> Some Fell
            | _, _, Some LeftHow.Fled -> Some Fled
            | _, _, Some LeftHow.Yielded -> Some Yielded
            | _ when combatant.Side = FoeSide && gaveUp id -> Some Yielded
            | _ -> None

        Option.map2 (fun character loss -> character, loss) (after.Characters.TryFind id) loss)

/// Words near someone's name that tell each loss, as pages write them.
let private words (loss: Loss) =
    let falling =
        [ @"collaps\w*"
          @"slump\w*"
          @"crumpl\w*"
          @"topp\w*"
          @"tumbl\w*"
          @"sprawl\w*"
          @"crash\w*"
          @"fell"
          @"falls?"
          @"falling"
          @"fallen"
          @"sank"
          @"sinks?"
          @"sunk"
          @"dropp\w*"
          @"motionless"
          @"limp"
          @"still\w*"
          @"heap" ]

    match loss with
    | Fell ->
        falling
        @ [ @"unconscious\w*"
            @"senseless"
            @"insensible"
            @"dark"
            @"darkness"
            @"black\w*"
            @"consciousness"
            @"haze"
            @"faded?"
            @"world (?:tilted|went|slipped|spun)"
            @"knocked (?:down|out|cold)" ]
    | Died ->
        falling
        @ [ @"die[sd]?"
            @"dying breath"
            @"dead"
            @"death"
            @"kill\w*"
            @"slain"
            @"lifeless"
            @"last breath"
            @"corpse"
            @"life"
            @"shatter\w*"
            @"silenc\w*"
            @"destroy\w*"
            @"dissol\w*"
            @"unravel\w*"
            @"nothingness"
            @"drifted away"
            @"light (?:left|had left|went out|died|gone)"
            @"did not (?:stir|breathe)"
            @"final (?:\w+ )?(?:breath|rattle|struggle|gasp)"
            @"breath(?:ed|es)? no more" ]
    | Yielded ->
        [ @"yield\w*"
          @"surrender\w*"
          @"(?:gave|gives?|giving|given) (?:up|in)"
          @"dropp?(?:ed|ing|s) (?:his|her|its|their|the)"
          @"let (?:his|her|its|their|the) \w+ (?:fall|drop|slip)"
          @"threw down"
          @"laid down"
          @"lower\w*"
          @"hands (?:up|raised|open|high)"
          @"mercy"
          @"no more fight"
          @"will to fight"
          @"defeat\w*"
          @"fight (?:left|drained|had gone|went)"
          @"(?:stopped|ceased|quit) fighting"
          @"knees"
          @"cower\w*"
          @"plead\w*"
          @"begg?\w*"
          @"no longer (?:a danger|a threat|fighting)" ]
    | Fled ->
        [ @"fled"
          @"flee\w*"
          @"flight"
          @"ran"
          @"runs?"
          @"running"
          @"bolt\w*"
          @"tail"
          @"scrambl\w*"
          @"retreat\w*"
          @"vanish\w*"
          @"disappear\w*"
          @"escap\w*"
          @"gone"
          @"slipp?ed away"
          @"dart\w*"
          @"scurr\w*"
          @"swallowed"
          @"away"
          @"limp(?:ed|ing) (?:off|blindly|back|into|toward)"
          @"turned (?:his|her|its|their) back" ]

let private sentences (text: string) = Regex.Split(text, @"(?<=[.!?]['’”""]?)\s+") |> Array.toList

/// Words a page uses for a foe in place of its name.
let private anyFoe =
    Cues.wholeWords
        [ "creature"
          "beast"
          "monster"
          "attacker"
          "assailant"
          "foe"
          "enemy"
          "figure"
          "man"
          "woman"
          "brute"
          "bandit"
          "guardian"
          "machine"
          "construct"
          "predator"
          "stranger"
          "intruder"
          "lurker"
          "thing" ]

/// Whether a page tells this loss of someone, by their name and whether they are a foe: a word for it in a sentence that
/// names them, or in one after it that may still be about them. A page goes on with "she" for a hero until it names another
/// hero (`others`); a foe is left sooner, so two sentences are read.
let tells (narration: string) (others: string list) (name: string) (isFoe: bool) (loss: Loss) =
    let told = Cues.wholeWords (words loss)

    let names (sentence: string) = Cues.namesSomeone name name sentence || (isFoe && anyFoe.IsMatch sentence)

    let read = sentences narration

    read
    |> List.mapi (fun index sentence -> index, sentence)
    |> List.exists (fun (index, sentence) ->
        names sentence
        && (told.IsMatch sentence
            || read
               |> List.skip (index + 1)
               |> List.takeWhile (fun next ->
                   not (others |> List.exists (fun other -> Cues.namesSomeone other other next)))
               |> List.truncate (if isFoe then 2 else 6)
               |> List.exists told.IsMatch))

/// The peoples a page may call a hero by ("the dwarf").
let private peoples =
    Cues.wholeWords
        [ "dwarf"
          "elf"
          "half-elf"
          "halfling"
          "human"
          "gnome"
          "orc"
          "half-orc"
          "tiefling"
          "dragonborn"
          "goliath" ]

/// Someone's name, class and people: every word a page may call them by.
let private calledBy (character: Character) =
    [ yield character.Name
      yield! Option.toList character.Class
      for found in peoples.Matches character.Concept do
          yield found.Value ]
    |> String.concat " "

/// `tells` for a loss of the round that ended in `world`.
let isTold (world: World) (narration: string) (character: Character, loss: Loss) =
    let others =
        world.Party
        |> List.filter ((<>) character.Id)
        |> List.choose world.Characters.TryFind
        |> List.map _.Name

    tells narration others (calledBy character) (character.Kind = NonPlayer) loss

/// Code's own sentence for a loss, for a page that still does not tell it.
let sentence (character: Character, loss: Loss) =
    match loss with
    | Fell -> $"{character.Name} had fallen, and lay unconscious."
    | Died -> $"{character.Name} was dead."
    | Yielded -> $"{character.Name} had given up the fight."
    | Fled -> $"{character.Name} had run from the fight and was gone."
