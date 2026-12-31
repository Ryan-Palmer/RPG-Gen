/// A blow with a weapon that nobody here has (#582, docs/design/no-such-weapon.md): "Mira shoots at the wolf with a sling", and she
/// has none. Such an order comes with no weapon, and was played as a punch. Code refuses it by the player's own words, and only for
/// a weapon of the SRD's tables; in any doubt the blow is played as before.
module RPGGen.Core.NoSuchWeapon

open System.Text.RegularExpressions

let private pattern text = Regex(text, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// The weapons that a player may mean by one another's names: "my longsword" is no lie for a hero with a Shortsword.
let private kinds =
    [ [ "shortbow"; "longbow" ], [ "bow" ]
      [ "light-crossbow"; "hand-crossbow"; "heavy-crossbow" ], [ "crossbow" ]
      [ "shortsword"; "longsword"; "greatsword"; "rapier"; "scimitar" ], [ "sword" ]
      [ "handaxe"; "battleaxe"; "greataxe" ], [ "axe" ]
      [ "light-hammer"; "warhammer"; "maul" ], []
      [ "spear"; "javelin"; "trident"; "pike"; "lance"; "halberd"; "glaive" ], []
      [ "mace"; "morningstar"; "flail" ], []
      [ "club"; "greatclub"; "quarterstaff" ], []
      [ "musket"; "pistol" ], [] ]

/// Each name that may be said, with the kinds of weapon that answer to it.
let private names =
    let grouped = kinds |> List.collect fst |> Set.ofList

    [ for keys, general in kinds do
          for key in keys do
              (Srd.tryWeapon key).Value.Name.ToLowerInvariant(), keys

          for name in general do
              name, keys
      for weapon in Srd.weapons do
          if not (grouped.Contains weapon.Key) then
              weapon.Name.ToLowerInvariant(), [ weapon.Key ] ]
    // "Light crossbow" before "crossbow".
    |> List.sortByDescending (fst >> String.length)

let private namesText =
    names |> List.map (fst >> fun name -> name.Replace(" ", @"[\s-]?")) |> String.concat "|"

/// The weapon in use: "with a sling", "draws her old bow". Not "a whip of its tail".
let private inUse =
    pattern
        $@"\b(?:with|using|us(?:es?|ing)|draw(?:s|ing)?|swing(?:s|ing)?|fir(?:es?|ing)|loos(?:es?|ing)|shoot(?:s|ing)?|aim(?:s|ing)?|rais(?:es?|ing)|lift(?:s|ing)?|level(?:s|ling)?|load(?:s|ing)?|wield(?:s|ing)?|thrust(?:s|ing)?|driv(?:es?|ing)|hurl(?:s|ing)?|throw(?:s|ing)?)\s+(?<whose>an?|the|my|his|her|their)\s+(?:[a-z-]+\s+){{0,2}}?(?<name>{namesText})\b(?!\s+of\b|['’])"

/// Words by which a hero comes to a weapon in the same line, or that do not have it used: then nothing is refused.
let private inDoubt =
    pattern
        $@"\b(?:grab\w*|snatch\w*|seiz\w*|wrest\w*|scoop\w*|borrow\w*|lend\w*|gives?|pass(?:es)?|catch\w*|finds?|buys?|steals?|conjur\w*|summon\w*|fashion\w*|improvis\w*|breaks?|tears?|picks?\s+up|hands?\s+(?:him|her|them|me|over)|without|never|instead|pretend\w*|not)\b|n['’]t\b|\btak(?:es?|ing)\s+(?:up\s+)?(?:an?|the|his|her|their|my)\s+(?:[a-z-]+\s+){{0,2}}?(?:{namesText})\b"

/// Somebody here has such a weapon, it lies here or was laid down, a shop here sells it, or the place or the last page tells of one.
let private isHere (world: World) (page: string) (actor: Character) (keys: string list) =
    let isIt (item: Item) =
        match item.Kind with
        | Weapon key -> List.contains key keys
        | _ -> false

    // "Moonfang, a longsword" by its kind; a harpoon called a spear, a sign with crossed axes, by the word.
    let words =
        keys
        |> List.map (fun key -> (Srd.tryWeapon key).Value.Name.ToLowerInvariant().Split(' ') |> Array.last)

    let isTold (text: string) =
        let told = Objects.words text

        words
        |> List.exists (fun name ->
            told.Contains name
            || [ "sword"; "bow"; "axe"; "hammer" ]
               |> List.exists (fun general -> name.EndsWith general && told.Contains general))

    let sold =
        [ for keeper, shop in Map.toList world.Shops do
              if world.Characters.TryFind keeper |> Option.exists (fun one -> one.Location = actor.Location) then
                  yield! Map.keys shop.Stock ]

    Objects.known world |> Set.exists isTold
    || isTold page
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

/// The weapon that this order's blow is made with by the player's words, when nobody here has one. The order's own sentence
/// names it too, or it is "her bow" and the line names no other hero: it may tell of somebody else's weapon.
let private missing (world: World) (page: string) (input: string) (order: PlannedAction) =
    match world.Characters.TryFind order.Actor with
    | Some actor when order.Kind.IsAttack && List.contains actor.Id world.Party && not (World.isAnimal actor) ->
        let words = Cues.outsideQuotes input

        let isAlone =
            World.heroes world
            |> List.forall (fun hero ->
                hero.Id = actor.Id || not (Cues.namesSomeone hero.Name (Id.character hero.Id) input))

        if inDoubt.IsMatch words then
            None
        else
            inUse.Matches words
            |> Seq.tryPick (fun found ->
                let said = found.Groups["name"].Value.ToLowerInvariant()
                let whose = found.Groups["whose"].Value.ToLowerInvariant()
                let isNamed (text: string) = Cues.hasWord said (text.ToLowerInvariant())
                let isTheirs = isAlone && List.contains whose [ "my"; "his"; "her"; "their" ]

                names
                |> List.tryFind (fun (name, _) -> name = said.Replace('-', ' ') || name.Replace(" ", "") = said)
                |> Option.filter (fun (_, keys) ->
                    (isNamed order.Intent || isTheirs) && not (isHere world page actor keys))
                |> Option.map (fun (name, _) -> reason world actor name))
    | _ -> None

/// The orders with each such blow refused. `page`: the page the player has just read; what it tells of may be at hand, though no
/// item. With what each refused hero is told.
let refuse (world: World) (page: string) (input: string) (orders: PlannedAction list) =
    let checkedOrders = orders |> List.map (fun order -> order, missing world page input order)

    checkedOrders
    |> List.map (fun (order, why) ->
        match why with
        | Some why -> { order with Kind = Impossible why }
        | None -> order),
    checkedOrders |> List.choose snd |> List.distinct

/// What the player is told in place of a page, when the words give nobody anything else to do.
let reply (world: World) (told: string list) (heroes: CharacterId list) =
    let who = heroes |> List.distinct |> List.map (World.characterName world)
    let verb = if who.Length = 1 then "does" else "do"
    let told = told |> List.map (fun why -> why + ".") |> String.concat " "
    $"{told} {SheetTalk.notPlayed} What {verb} {Names.joinAnd who} do?"
