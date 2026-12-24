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
          @"(?:lay|lies|lying|went|goes|gone|grew|fell|falls|held|deathly|perfectly|utterly|completely) still"
          @"stilled"
          @"stillness"
          @"heap" ]

    match loss with
    | Fell ->
        falling
        @ [ @"unconscious\w*"
            @"senseless"
            @"insensible"
            @"(?:went|go|goes|going|turned|grew) dark"
            @"(?:in|into|to|by) (?:the |a )?dark(?:ness)?"
            @"dark(?:ness)? (?:took|takes|claimed|closed|rose|rushed|swallowed|pressed|came|edged)"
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
            @"life (?:left|leaves|had left|went|drained|faded|ebbed|fled|gone)"
            @"(?:the|his|her|its|their|of) life"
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
          @"beg(?:s|ged|ging)?"
          @"no longer (?:a danger|a threat|fighting)" ]
    | Fled ->
        [ @"fled"
          @"flee\w*"
          @"flight"
          @"ran"
          @"runs?"
          @"running"
          @"bolted"
          @"bolt(?:s|ing) (?:for|into|away|toward|towards|down|through)"
          @"tail"
          @"scrambl\w*"
          @"retreat\w*"
          @"vanish\w*"
          @"disappear\w*"
          @"escap\w*"
          @"gone"
          @"slipp?ed away"
          @"dart(?:ed|s|ing) (?:for|into|away|off|toward|towards|down|through|back)"
          @"scurr\w*"
          @"swallowed"
          @"(?:turn|slink|slunk|limp|crawl|race|back|hurr|lop|sped|speed|crept|creep|stagger|stumbl|drag|bound|pull|skitter|slither|loped|melt|fad|broke|break|tore|flew|dash)\w*(?: \w+)? away"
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

/// The sentences of a page, by number, that tell this loss of the one `names` finds: a word for it in a sentence that
/// names them, or in one after it that may still be about them. A page goes on with "she" for a hero until it names another
/// hero (`others`); a foe is left sooner, so two sentences are read.
let private tellings (narration: string) (others: string list) (names: string -> bool) (isFoe: bool) (loss: Loss) =
    let told = Cues.wholeWords (words loss)
    let read = sentences narration |> List.indexed

    read
    |> List.filter (snd >> names)
    |> List.choose (fun (index, _) ->
        read
        |> List.skip index
        |> List.truncate (if isFoe then 3 else 7)
        |> List.takeWhile (fun (at, next) ->
            at = index || not (others |> List.exists (fun other -> Cues.namesSomeone other other next)))
        |> List.tryFind (snd >> told.IsMatch))
    |> List.distinct

/// Whether a page tells this loss of someone, by their name and whether they are a foe.
let tells (narration: string) (others: string list) (name: string) (isFoe: bool) (loss: Loss) =
    let names (sentence: string) = Cues.namesSomeone name name sentence || (isFoe && anyFoe.IsMatch sentence)
    tellings narration others names isFoe loss |> List.isEmpty |> not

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

/// Whether a sentence names a hero: by name, or by their class or people ("the ranger", "the dwarf").
let private namesHero (character: Character) =
    let called =
        Cues.wholeWords
            [ yield! Option.toList character.Class
              for found in peoples.Matches character.Concept do
                  yield found.Value ]

    let isCalled = character.Class.IsSome || peoples.IsMatch character.Concept

    fun (sentence: string) ->
        Cues.namesSomeone character.Name (Id.character character.Id) sentence
        || (isCalled && called.IsMatch sentence)

/// Words that tell a loss of several at once.
let private several =
    Cues.wholeWords [ "both"; "all"; "two"; "three"; "four"; "pair"; "they"; "last of"; "rest"; "others" ]

/// The losses of the round that ended in `world` which its page leaves out. Several foes with the same loss need a telling
/// each: one that names a foe by a word only it has, or one of them all, or as many sentences as there are such foes.
let untold (world: World) (narration: string) (losses: (Character * Loss) list) =
    let othersThan (character: Character) =
        world.Party
        |> List.filter ((<>) character.Id)
        |> List.choose world.Characters.TryFind
        |> List.map _.Name

    let isFoe (character: Character) = character.Kind = NonPlayer
    let wordsOf (character: Character) = Cues.namingWords (character.Name.ToLowerInvariant()) |> Set.ofList

    let isTold (character: Character, loss) =
        if isFoe character then
            let alike =
                losses
                |> List.filter (fun (other, its) -> isFoe other && its = loss && other.Id <> character.Id)
                |> List.map fst

            let own = Set.difference (wordsOf character) (alike |> List.map wordsOf |> Set.unionMany)

            let telling names = tellings narration (othersThan character) names true loss

            let byOwnWord =
                if own.IsEmpty then
                    []
                else
                    telling (fun sentence -> own |> Set.exists (fun word -> Cues.namesSomeone word word sentence))

            let shared =
                telling (fun sentence ->
                    Cues.namesSomeone character.Name character.Name sentence || anyFoe.IsMatch sentence)

            not byOwnWord.IsEmpty
            || shared.Length > alike.Length
            || shared |> List.exists (snd >> several.IsMatch)
        else
            tellings narration (othersThan character) (namesHero character) false loss |> List.isEmpty |> not

    losses |> List.filter (isTold >> not)

/// Code's own sentence for a loss, for a page that still does not tell it.
let sentence (character: Character, loss: Loss) =
    match loss with
    | Fell -> $"{character.Name} had fallen, and lay unconscious."
    | Died -> $"{character.Name} was dead."
    | Yielded -> $"{character.Name} had given up the fight."
    | Fled -> $"{character.Name} had run from the fight and was gone."
