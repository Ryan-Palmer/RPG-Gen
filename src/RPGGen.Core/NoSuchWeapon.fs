/// A blow with a weapon that nobody here has (#582, docs/design/no-such-weapon.md): "Mira shoots at the wolf with a sling", and she
/// has none. Such an order comes with no weapon, and was played as a punch. Code refuses it by the player's own words, and only for
/// a weapon of the SRD's tables; in any doubt the blow is played as before.
module RPGGen.Core.NoSuchWeapon

open System.Text.RegularExpressions

let private pattern text = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// Weapons that a player may mean by one another's names, with the names for the sort and other words for one: "my longsword" is no
/// lie for a hero with a Shortsword, nor "my axe" for one with a Hatchet.
let private kinds =
    [ [ "shortbow"; "longbow"; "light-crossbow"; "hand-crossbow"; "heavy-crossbow" ], [ "bow"; "crossbow" ], []
      [ "shortsword"; "longsword"; "greatsword"; "rapier"; "scimitar" ], [ "sword" ], [ "blade"; "dagger"; "knife" ]
      [ "dagger" ], [], [ "blade"; "knife"; "dirk"; "stiletto" ]
      [ "handaxe"; "battleaxe"; "greataxe" ], [ "axe" ], [ "hatchet"; "halberd"; "cleaver" ]
      [ "spear"; "javelin"; "trident"; "pike"; "lance"; "halberd"; "glaive" ], [], [ "harpoon"; "pitchfork"; "polearm" ]
      [ "light-hammer"
        "warhammer"
        "maul"
        "mace"
        "morningstar"
        "flail"
        "club"
        "greatclub"
        "quarterstaff" ],
      [],
      [ "hammer"; "mallet"; "cudgel"; "staff"; "stick"; "branch" ]
      [ "musket"; "pistol" ], [], [ "gun"; "rifle" ] ]

let private spoken key = (Srd.tryWeapon key).Value.Name.ToLowerInvariant()

/// Each name that may be said, with the kinds of weapon that answer to it and the other words for one.
let private names =
    let grouped = kinds |> List.collect (fun (keys, _, _) -> keys) |> Set.ofList

    [ for keys, general, others in kinds do
          for name in List.map spoken keys @ general do
              name, (keys, general @ others)
      for weapon in Srd.weapons do
          if not (grouped.Contains weapon.Key) then
              spoken weapon.Key, ([ weapon.Key ], []) ]
    // "Light crossbow" before "crossbow".
    |> List.sortByDescending (fst >> String.length)

let private namesText =
    names |> List.map (fst >> fun name -> name.Replace(" ", @"[\s-]?")) |> String.concat "|"

let private weaponSaid =
    $@"(?:(?!(?:own|spiritual|spectral|ghostly|magical?)\b)[a-z-]+\s+){{0,2}}?(?<name>{namesText})\b(?!-|\s+(?:of|from)\b|['’])"

let private verbs =
    "draw|swing|fire|loose|shoot|aim|raise|lift|level|load|ready|wield|thrust|drive|hurl|throw|unsheathe|crack"

/// The hero uses the weapon, as its subject: "Mira draws her bow", "I try to throw a dagger", "ducks and swings an axe".
let private drawn (hero: string) =
    pattern
        $@"(?:^\s*|[,.;]\s*|\b(?:and|then|I|{hero})\s+)(?:[a-z]+ly\s+)?(?:(?:tr(?:y|ies)|attempts?|prepares?|goes)\s+to\s+)?(?:{verbs})s?\s+(?:an?|my|his|her|their)\s+{weaponSaid}"

/// A blow with it: "with my sling", "hits him with her mace". Not "the man with a whip": he may have it.
let private struckWith =
    pattern
        $@"\bwith\s+my\s+{weaponSaid}|\b(?:(?:strike|attack|hit|stab)s?\s+with\s+(?:an?|his|her|their)|it\s+with\s+(?:an?|his|her|their)|him\s+with\s+(?:an?|her|their)|her\s+with\s+(?:an?|his|their)|them\s+with\s+(?:an?|his|her))\s+{weaponSaid}"

/// The same at an animal, by its name: it has none.
let private struckAnimalWith (animal: string) = pattern $@"\b(?:{animal})\s+with\s+(?:an?|his|her|their)\s+{weaponSaid}"

/// A shot, whoever it is at.
let private shot =
    pattern $@"\b(?:shoot|fire|loose)s?\b[^.,;]*\bwith\s+(?:an?|his|her|their)\s+{weaponSaid}"

/// Words by which a hero comes to a weapon in the same line, strikes with the body or only speaks of the weapon: then nothing is
/// refused.
let private inDoubt =
    pattern
        @"\b(?:grab\w*|snatch\w*|seiz\w*|wrest\w*|wrench\w*|scoop\w*|pull\w*|yank\w*|rip(?:s|ped)?|pluck\w*|retriev\w*|recover\w*|gets?|got|disarm\w*|borrow\w*|lend\w*|lent|gives?|gave|given|pass(?:es|ed)?|catch\w*|caught|finds?|found|buys?|bought|steals?|stole|conjur\w*|summon\w*|fashion\w*|improvis\w*|makeshift|whittl\w*|makes?|made|breaks?|broken?|tears?|tore|picks?|picked|tak(?:es?|ing)(?!\s+(?:\w+\s+)?aim)|took|hands?\s+(?:him|her|them|me|over)|without|never|not|instead|pretend\w*|wish\w*|could|would|like|as\s+(?:if|though)|mock\w*|kick\w*|punch\w*|fists?|racks?|armou?ry)\b|n['’]t\b"

/// A place or page that has weapons of every sort.
let private inArms = pattern @"\b(?:weapons|weapon\s+racks?|armou?ry|arsenal|armou?rer)\b"

/// Somebody here has such a weapon, it lies here or was laid down, a shop here sells it, or the place or a late page tells of one.
let private isHere (world: World) (told: string) (actor: Character) (keys: string list, others: string list) =
    let isIt (item: Item) =
        match item.Kind with
        | Weapon key -> List.contains key keys
        | _ -> false

    // "Moonfang, a longsword" by its kind; a harpoon called a spear, a sign with crossed axes, by the word.
    let names = others @ (keys |> List.map (fun key -> spoken(key).Split(' ') |> Array.last))

    let isTold (text: string) =
        let words = Objects.words text
        names |> List.exists words.Contains || inArms.IsMatch text

    let sold =
        [ for keeper, shop in Map.toList world.Shops do
              if world.Characters.TryFind keeper |> Option.exists (fun one -> one.Location = actor.Location) then
                  yield! Map.keys shop.Stock ]

    Objects.known world |> Set.exists isTold
    || isTold told
    || sold |> List.exists isTold
    || World.present world |> List.exists (fun person -> person.Attacks |> List.exists (_.Name >> isTold))
    || world.Items.Values
       |> Seq.exists (fun item ->
           isIt item
           && not (item.Tags.Contains "destroyed")
           && (world.Lying.ContainsKey item.Id
               || (match item.Holder with
                   | HeldBy holder ->
                       world.Characters.TryFind holder |> Option.exists (fun one -> one.Location = actor.Location)
                   | _ -> false)))

/// What a refused order says, and what the player is told: "Mira has no sling, only a shortsword".
let private reason (world: World) (actor: Character) (name: string) =
    let told (item: Item) =
        let name = (Cues.ownName item).Trim()

        if Srd.weapons |> List.exists (fun weapon -> weapon.Name = name) then
            $"a {name.ToLowerInvariant()}"
        else
            $"the {name}"

    match AttackChoice.offeredWeapons world actor with
    | [] -> $"{actor.Name} has no {name}, and no other weapon"
    | own -> $"{actor.Name} has no {name}, only {own |> List.map told |> List.distinct |> Names.joinAnd}"

/// The weapon that this order's blow is made with, when nobody here has one: by the player's words and by the order's own sentence.
let private missing (world: World) (told: string) (input: string) (order: PlannedAction) =
    match order.Kind, world.Characters.TryFind order.Actor with
    | Attack(foe, _), Some actor when List.contains actor.Id world.Party && not (World.isAnimal actor) ->
        let wordsFor (name: string) = Cues.namingWords name |> List.map Regex.Escape |> String.concat "|"

        let weaponsIn (text: string) =
            [ drawn (wordsFor actor.Name)
              struckWith
              shot
              match world.Characters.TryFind foe with
              | Some animal when World.isAnimal animal -> struckAnimalWith (wordsFor animal.Name)
              | _ -> () ]
            |> List.collect (fun used -> [ for found in used.Matches text -> found.Groups["name"].Value ])
            |> List.map (fun said -> Regex.Replace(said.ToLowerInvariant(), @"[\s-]", ""))

        let words = Cues.outsideQuotes input
        let lowered = words.ToLowerInvariant()

        // "With my sword, then with my dagger": a blow that she can make.
        let namesOwn =
            AttackChoice.offeredWeapons world actor
            |> List.exists (fun own ->
                Cues.namingWords own.Name |> Seq.exists (fun word -> Cues.hasWord (word.ToLowerInvariant()) lowered))

        if namesOwn || inDoubt.IsMatch words then
            None
        else
            let intended = weaponsIn order.Intent

            weaponsIn words
            |> List.filter (fun said -> List.contains said intended)
            |> List.tryPick (fun said -> names |> List.tryFind (fun (name, _) -> name.Replace(" ", "") = said))
            |> Option.filter (fun (_, sort) -> not (isHere world told actor sort))
            |> Option.map (fun (name, _) -> reason world actor name)
    | _ -> None

/// The orders with each such blow refused, and what each refused hero is told. `told`: the last pages; what they tell of may be at
/// hand, though no item.
let refuse (world: World) (told: string) (input: string) (orders: PlannedAction list) =
    let checkedOrders = orders |> List.map (fun order -> order, missing world told input order)

    checkedOrders
    |> List.map (fun (order, why) ->
        match why with
        | Some why -> { order with Kind = Impossible why }
        | None -> order),
    checkedOrders
    |> List.choose (fun (order, why) -> why |> Option.map (fun why -> order.Actor, why))
    |> List.distinct

/// What the player is told in place of a page, when the words give nobody anything else to do.
let reply (world: World) (refused: (CharacterId * string) list) =
    let who = refused |> List.map fst |> List.distinct |> List.map (World.characterName world)
    let verb = if who.Length = 1 then "does" else "do"
    let told = refused |> List.map (fun (_, why) -> why + ".") |> String.concat " "
    $"{told} {SheetTalk.notPlayed} What {verb} {Names.joinAnd who} do?"
