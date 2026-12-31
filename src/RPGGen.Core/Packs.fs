/// What the packs from the classes' kits hold, and what the heroes use up of it (docs/design/pack-counts.md). The SRD's own
/// numbers hold: a page writes `PackUsed` only when something goes, so what is left is worked out, and an old story needs nothing.
module RPGGen.Core.Packs

open System.Text.RegularExpressions

let private options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant

let private isLive (item: Item) = not (item.Tags.Contains "destroyed")

/// Each thing in this pack, with how many are left; None: it is not used up.
let contents (world: World) (pack: Item) : (string * int option) list =
    Srd.packContents pack.Name
    |> List.map (fun (thing, count) ->
        let used = world.PackUsed.TryFind(pack.Id, thing) |> Option.map _.Count |> Option.defaultValue 0
        thing, count |> Option.map (fun count -> max 0 (count * max 1 pack.Quantity - used)))

/// A torch and a candle burn for an hour, so the last one is in hand a while after it has left the pack.
let private burnsFor = 60

let private isBurning (world: World) (pack: Item) (thing: string) =
    List.contains thing [ "torches"; "candles" ]
    && world.PackUsed.TryFind(pack.Id, thing)
       |> Option.exists (fun used -> World.minutes world.Clock - World.minutes used.At <= burnsFor)

/// What the pack still has, and what burns.
let holds (world: World) (pack: Item) : string list =
    contents world pack
    |> List.filter (fun (thing, left) -> left <> Some 0 || isBurning world pack thing)
    |> List.map fst

/// The same in words, for the sheet and the storyteller: "oil (2 flasks)", "10 torches", "rope".
let told (world: World) (pack: Item) : string list =
    contents world pack
    |> List.choose (fun (thing, left) ->
        match thing, left with
        | _, Some 0 when isBurning world pack thing -> Some $"no more {thing} (the last one burns)"
        | _, Some 0 -> None
        | "oil", Some 1 -> Some "oil (1 flask)"
        | "oil", Some left -> Some $"oil ({left} flasks)"
        | "parchment", Some 1 -> Some "parchment (1 sheet)"
        | "parchment", Some left -> Some $"parchment ({left} sheets)"
        | ("caltrops" | "ball bearings" | "holy water"), Some left when left > 1 -> Some $"{thing} ({left})"
        | ("caltrops" | "ball bearings" | "holy water"), _ -> Some thing
        | "torches", Some 1 -> Some "1 torch"
        | _, Some 1 -> Some $"1 {thing.TrimEnd 's'}"
        | _, Some left -> Some $"{left} {thing}"
        | _, None -> Some thing)

/// What came of it, for the page: "Bram's Explorer's Pack: 1 torch used up, 9 left". `world`: after it.
let toldUse (world: World) (pack: ItemId) (thing: string) (count: int) =
    match world.Items.TryFind pack with
    | None -> $"{count} of the {thing} used up"
    | Some pack ->
        let left = contents world pack |> List.tryPick (fun (name, left) -> if name = thing then left else None)
        $"{pack.Name}: {count} of the {thing} used up, {left |> Option.defaultValue 0} left"

/// The words between what is done and the thing: "throws [a flask of] oil", not "throws a stone at the oil".
let private between =
    @"(?<said>(?:(?!(?:and|or|then|but|with|at|by|like|as|spell|source|from|on|onto|into|near|to)\b)[\w'’-]+ ){0,6})"

/// Done, or tried: not what is only wished, planned or denied, and no "light" that is a thing ("by the light of a torch").
let private does (verbs: string) (thing: string) =
    Regex(
        $@"(?<!\b(?:not|never|(?<!\b(?:tr(?:y|ies)|attempts?) )to|can|could|will|would|cannot|or|the|a|his|her|their|its|our|by|casts?) |n['’]t )\b(?:{verbs}) {between}(?:{thing})\b",
        options
    )

let private flings =
    "uses?|throws?|hurls?|toss(?:es)?|lobs?|flings?|smash(?:es)?|pours?|splash(?:es)?|spills?|empt(?:y|ies)|sprinkles?"

let private strews =
    "uses?|throws?|hurls?|toss(?:es)?|flings?|scatters?|strews?|spreads?|drops?|pours?|rolls?|empt(?:y|ies)"

let private lights = "lights?|strikes?|kindles?|ignites?"

/// The words that use a thing up, and the thing as they name it.
let private uses: (string * string * Regex list) list =
    [ "oil",
      @"\boil\b",
      [ does flings @"oil(?![ -]?(?:lamps?|lanterns?|cloths?|jars?))"
        does "fills?|refills?|refuels?" @"\w+ with (?:the |some |her |his |their |our |more )?(?:lamp )?oil" ]
      "caltrops", @"\bcaltrops?\b", [ does strews "caltrops?" ]
      "ball bearings", @"\bball bearings?\b", [ does strews "ball bearings?" ]
      "torches", @"\btorch(?:es)?\b", [ does lights @"torch(?:es)?(?! (?:from|out|down|away|aside))" ]
      "candles", @"\bcandles?\b", [ does lights "candles?" ]
      "rations", @"\brations?\b", [ does "eats?|shares?|chews?|feeds?|throws?|toss(?:es)?" "rations?" ]
      "holy water", @"\bholy water\b", [ does flings "holy water" ]
      "parchment",
      @"\bparchment\b",
      [ does
            "writes?|draws?|sketch(?:es)?|scribbles?"
            @"(?:\w+ )?on (?:(?:a|an|some|her|his|their|our|the) )?(?:(?:sheet|piece)s? of )?parchment" ] ]

/// Something that the player's words use up.
type private Use =
    {
        Thing: string
        Count: int
        /// The hero named last before it.
        By: CharacterId option
    }

/// The hero whom the words name last.
let private lastNamed (world: World) (words: string) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.collect (fun hero ->
        [ for part in hero.Name.Split ' ' do
              if part.Length >= 3 then
                  for found in Regex.Matches(words, Cues.wordPattern (part.ToLowerInvariant()), options) do
                      found.Index, hero.Id ])
    |> function
        | [] -> None
        | named -> Some(snd (List.maxBy fst named))

let private naming thing (words: string) =
    uses |> List.exists (fun (name, called, _) -> name = thing && Regex.IsMatch(words, called, options))

/// What the words use up. Not what is said aloud or asked.
let private usedIn (world: World) (input: string) : Use list =
    let unspoken = Regex.Replace(input, "\"[^\"]*\"|“[^”]*”", "_")

    [ for sentence in Regex.Split(unspoken, @"(?<=[.!?;])\s+|\n+") do
          if not (sentence.TrimEnd().EndsWith '?') then
              for thing, _, patterns in uses do
                  for pattern in patterns do
                      for found in pattern.Matches sentence do
                          let said = found.Groups["said"].Value

                          let named =
                              Regex.Matches(said, $@"(?<![\w-]){Text.number}(?![\w-])", options)
                              |> Seq.tryLast
                              |> Option.bind (_.Value >> Text.numberOf)

                          let before = sentence[.. found.Index - 1]

                          let isForAll =
                              thing = "rations" && found.Value.EndsWith "s" && Regex.IsMatch(before, @"\bwe\b", options)

                          { Thing = thing
                            Count = named |> Option.defaultValue (if isForAll then world.Party.Length else 1)
                            By = lastNamed world before } ]

/// The packs of the party who are here, the user's own first.
let private packsFor (world: World) (user: CharacterId) =
    user :: (world.Party |> List.except [ user ])
    |> List.choose world.Characters.TryFind
    |> List.filter (fun hero -> hero.Location = world.PartyLocation)
    |> List.collect (fun hero -> World.itemsHeldBy hero.Id world |> List.filter isLive)

/// One that is no part of a pack: in the user's hand, or lying here.
let private isLoose (world: World) (user: CharacterId) (thing: string) =
    World.itemsHeldBy user world @ World.itemsAt world.PartyLocation world
    |> List.exists (fun item -> isLive item && (Srd.packContents item.Name).IsEmpty && naming thing item.Name)

/// What the page's acts use up, by the player's own words (`input`) and once an act that names the thing was played: too little is
/// counted rather than too much. A thing that a hero has beside the
/// pack goes first, and not by this.
let usedUp (world: World) (input: string) (actions: PlannedAction list) (rolls: RollResult list) : Event list =
    let isStopped (action: PlannedAction) =
        let own =
            rolls
            |> List.filter (function
                | Refused(who, _)
                | Skipped(who, _) -> who = action.Actor
                | _ -> false)

        action.Kind.IsImpossible || not own.IsEmpty

    let played = actions |> List.filter (fun action -> List.contains action.Actor world.Party)

    let actOf (used: Use) =
        played
        |> List.filter (fun action -> used.By |> Option.forall ((=) action.Actor))
        |> List.tryFind (fun action -> naming used.Thing action.Intent)

    let take (world: World) (used: Use) =
        match actOf used with
        | Some action when not (isStopped action) && not (isLoose world action.Actor used.Thing) ->
            ((used.Count, []), packsFor world action.Actor)
            ||> List.fold (fun (wanted, events) pack ->
                let left =
                    contents world pack
                    |> List.tryPick (fun (thing, left) -> if thing = used.Thing then left else None)
                    |> Option.defaultValue 0

                match min wanted left with
                | 0 -> wanted, events
                | taken -> wanted - taken, events @ [ PackUsed(pack.Id, used.Thing, taken) ])
            |> snd
        | _ -> []

    // Two uses of one line may take from one pack: together no more than it has.
    usedIn world input
    |> List.groupBy (fun used -> used.Thing, used.By)
    |> List.collect (fun ((thing, by), uses) ->
        take
            world
            { Thing = thing
              By = by
              Count = uses |> List.sumBy _.Count })

/// Why the hero cannot do this act: it uses up a thing that a pack of theirs had, and nobody here has one left.
let refusal (world: World) (actor: Character) (input: string) (action: PlannedAction) : string option =
    let isOut thing =
        let packs = packsFor world actor.Id

        let had =
            World.itemsHeldBy actor.Id world
            |> List.exists (fun pack -> contents world pack |> List.contains (thing, Some 0))

        had
        && not (isLoose world actor.Id thing)
        && packs
           |> List.forall (fun pack ->
               contents world pack |> List.forall (fun (name, left) -> name <> thing || left = Some 0))

    usedIn world input
    |> List.tryFind (fun used ->
        used.By |> Option.forall ((=) actor.Id) && naming used.Thing action.Intent && isOut used.Thing)
    |> Option.map (fun used -> $"{actor.Name} has no {used.Thing} left")
