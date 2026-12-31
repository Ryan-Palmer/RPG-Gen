/// What still lies on the bodies that the player searches (docs/design/after-fight-read.md). The page often tells that there is nothing of value on
/// somebody who has a scimitar and leather armour in the log. A search says so only in words, so a search that is missed changes nothing, and
/// what code tells is true whether they searched or not.
module RPGGen.Core.Fallen

open System.Text.RegularExpressions

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

/// Plain words of going through somebody's things. Not "look at", nor "check on".
let private searches =
    Regex(
        @"\b(?:search|(?<!\b(?:the|their|our|of|any|some|for|more|as)\s)loot|rifle|frisk|strip|ransack|rummage)(?:s|es|d|ed|ing|ping|ped)?\b|\bpat(?:s|ting)?\s+\w+(?:\s+\w+)?\s+down\b|\b(?:go(?:es)?\s+through|turns?\s+out)\b(?=.*\b(?:pockets?|belongings|body|bodies)\b)|\b(?:check|inspect|examine)(?:s|ing)?\b(?=.*\b(?:pockets?|belongings|valuables|weapons?|gear|useful|worth)\b)",
        options
    )

let private bodies =
    Regex(
        @"\b(?:bod(?:y|ies)|corpses?|carcass(?:es)?|fallen|dead)\b|(?<!\b(?:her|his|my|our|their|own)\s)\b(?:pockets?|belongings)\b|^\w+\s+(?:him|them)\b",
        options
    )

let private denies = Regex(@"\b(?:not|never|without|nobody)\b|n['’]t\b", options)

/// What it is searched for, after what is searched: "the warehouse | for signs of the raiders".
let private purpose = Regex(@"^(\S+\s+\S+.*?)\s+for\b.*$", options ||| RegexOptions.Singleline)

/// What the words search, clause by clause: the text from the search on, without what for.
let private searched (input: string) =
    Regex.Split(input, @"[.!?;]|,?\s+\b(?:while|but|leav(?:e|es|ing))\b")
    |> List.ofArray
    |> List.choose (fun clause ->
        let found = searches.Match clause

        if found.Success && not (denies.IsMatch(clause.Substring(0, found.Index))) then
            Some(purpose.Replace(clause.Substring found.Index, "$1"))
        else
            None)

/// The weapons and armour of one who is dead or beaten and knocked out. Nothing hidden, and nothing that the story's plan or a job waits for: how that
/// is found is the page's to tell.
let private arms (players: World) (world: World) (person: Character) =
    let planned = World.plannedThings world |> List.map _.Id

    World.itemsHeldBy person.Id world
    |> List.filter (fun item ->
        (item.Kind.IsWeapon || item.Kind.IsArmor)
        && players.Items.TryFind item.Id |> Option.exists (fun item -> not (item.Tags.Contains "hidden"))
        && not (item.Tags.Contains "destroyed" || item.Tags.Contains "hidden" || List.contains item.Id planned))

/// Beaten, and lying there unconscious (#546).
let private isOut (world: World) (person: Character) =
    Asked.isBeaten world person.Id && person.Conditions.ContainsKey Unconscious

/// What the party's search leaves out, a sentence for each body: the arms that are on it still, when `beat` names none of them. `players`: the page's
/// start as the players see it; `world`: as the page ends.
let left (players: World) (world: World) (input: string) (beat: string) : string list =
    let words = searched input

    let lying =
        PlayersView.present players
        |> List.choose (fun person -> world.Characters.TryFind person.Id)
        |> List.filter (fun person ->
            not (List.contains person.Id world.Party)
            && person.Location = world.PartyLocation
            && (person.Life = Dead || isOut world person))

    let isNamed (person: Character) = words |> List.exists (Cues.namesSomeone person.Name (Id.character person.Id))

    // Of the Drowned Scavenger and the Skeletal Scavenger, the one whose whole name stands there.
    let isNamedWhole (person: Character) =
        let whole = Cues.namingWords person.Name

        words
        |> List.exists (fun text ->
            whole |> List.forall (fun word -> Cues.hasWord (word.ToLowerInvariant()) (text.ToLowerInvariant())))

    let meant =
        match lying |> List.filter isNamedWhole, lying |> List.filter isNamed with
        | _ :: _ as whole, _ -> whole
        | [], [] when words |> List.exists bodies.IsMatch -> lying
        | [], named -> named

    let plainName (item: Item) =
        (Cues.ownName item).Split(' ', System.StringSplitOptions.RemoveEmptyEntries)
        |> String.concat " "
        |> _.ToLowerInvariant()

    // By the last word: "the fading light" is no light crossbow.
    let isTold (item: Item) =
        plainName item |> _.Split(' ') |> Array.last |> fun word -> Cues.namesSomeone word word beat

    [ for person in meant do
          match arms players world person with
          | [] -> ()
          | arms when arms |> List.exists isTold -> ()
          | arms ->
              let names = arms |> List.map plainName
              let verb = if names.Length = 1 then "is" else "are"
              let owner = if person.Name.EndsWith 's' then $"{person.Name}'" else $"{person.Name}'s"
              $"{owner} {Names.joinAnd names} {verb} still there to be taken." ]
    // Two bandits of one name.
    |> List.distinct
