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

        match count with
        | Some count -> thing, Some(max 0 (count * max 1 pack.Quantity - used))
        // The one rope may have been given away.
        | None when used >= max 1 pack.Quantity -> thing, Some 0
        | None -> thing, None)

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
let toldUse (how: string) (world: World) (pack: ItemId) (thing: string) (count: int) =
    match world.Items.TryFind pack with
    | Some pack when count < 0 -> $"{pack.Name}: the {thing} are in it again"
    | None -> $"{count} of the {thing} {how}"
    | Some pack ->
        let left = contents world pack |> List.tryPick (fun (name, left) -> if name = thing then left else None)
        $"{pack.Name}: {count} of the {thing} {how}, {left |> Option.defaultValue 0} left"

/// What may stand between the verb and the thing, so that the thing is what the verb is done to: "throws [a burning flask of] oil", not
/// "throws a stone at the oil", "throws his cloak over the oil" or "buys the merchant's oil".
let private between =
    "(?<said>(?:(?:a|an|the|his|her|their|our|my|its|another|some|more|all|both|last|first|remaining|other|old|new|fresh|lit|unlit|burning|flaming|lighted|spare"
    + "|additional|extra|few|whole|small|flasks?|vials?|bags?|bottles?|handfuls?|sheets?|pieces?|of|"
    + Text.number
    + ") ){0,7})"

/// What says, right behind the thing, that it is none of the pack's ("a torch he found", "the oil the smith gave him", "a torch lying
/// here", "from the barrel", "out of the lamp") or that it goes back in one or into a hand.
let private elsewhere =
    @"(?! (?:from (?:the|a|that)\b(?![\w'’ -]*\bpack\b)|(?:that|which|lying|hanging|standing|taken|found|given|bought|stolen|borrowed|made|out of(?! (?:[\w'’-]+ ){1,3}(?:pack|backpack)\b)|of the)\b"
    + @"|(?!(?:and|then)\b)(?:[\w'’-]+ ){1,3}(?:found|bought|gave|took|stole|made|picked|left|dropped|brought|got|sold)\b"
    + @"|(?:back )?(?:in|into|inside|to) (?:[\w'’-]+ ){0,2}(?:packs?|backpacks?|bags?|hands?|pouch|sack|pockets?|chest|box)\b))"

/// Not what is denied or only planned, and no noun.
let private notDone =
    @"(?<!\b(?:not|never|(?<!\b(?:tr(?:y|ies)|attempts?) )to|can|could|will|would|cannot|or|the|a|his|her|their|its|our|by|casts?) |n['’]t )"

/// Done, or tried: not what is only wished, planned or denied, and no "light" that is a thing ("by the light of a torch"). Not of
/// something from elsewhere.
let private does (verbs: string) (thing: string) =
    Regex($@"{notDone}\b(?:{verbs}) {between}(?:{thing})\b{elsewhere}", options)

let private flings =
    "uses?|throws?|hurls?|toss(?:es)?|lobs?|flings?|smash(?:es)?|pours?|splash(?:es)?|spills?|empt(?:y|ies)|sprinkles?"

let private eats = "eats?|shares?|chews?|feeds?|throws?|toss(?:es)?"

let private strews =
    "uses?|throws?|hurls?|toss(?:es)?|flings?|scatters?|strews?|spreads?|drops?|pours?|rolls?|empt(?:y|ies)"

let private lights = "lights?|kindles?|ignites?"

/// "Again": it is the same one.
let private notAgain = @"(?! (?:again|one last time)\b)"

/// "Lights the torch on the wall": it is the place's.
let private isOfPlace = Regex(@"^ (?:on|in|along|at|by|beside|around)\b", options)

/// "Lights a torch on the wall": so is this one. "In the dark", "by the door" say only where the hero stands.
let private isOnFixture =
    Regex(
        @"^ (?:on|in|along|at|by|beside|above|near|around) (?:[\w'’-]+ ){1,3}?(?:walls?|sconces?|brackets?|holders?|altars?|shrines?|chandeliers?|candlesticks?|candelabra|pillars?|columns?|statues?|graves?)\b",
        options
    )

/// Got by the same line before it is used: "buys a torch and lights a torch".
let private isGot (called: string) (before: string) =
    Regex.IsMatch(
        before,
        $@"\b(?:buys?|purchases?|finds?|picks? up|steals?|borrows?|makes?|(?:takes?|grabs?)(?=[^.]* (?:from|off) (?:the|a) (?!\w*pack))) [^.]*?{called}",
        options
    )

/// Only if something happens: too little is counted rather than too much.
let private isOnlyIf = Regex(@"\b(?:if|unless|in case|whenever)\b", options)

/// A bag holds some hundreds of balls: one of them, or a few, leave it as good as full.
let private isOfBag (thing: string) (said: string) (found: string) =
    List.contains thing [ "caltrops"; "ball bearings" ]
    && not (Regex.IsMatch(said, @"\bbags?\b", options))
    && (not (Regex.IsMatch(found, @"(?:caltrops|bearings)\b", options))
        || Regex.IsMatch(said, $@"(?<![\w-])(?:{Text.number}|handfuls?|few|pieces?)(?![\w-])", options))

/// What `/use` writes: "uses the torch from the Explorer's Pack".
let private fromPack (thing: string) = Regex($@"\buses? {between}(?:{thing}) from the [\w'’ -]*\bpack\b", options)

/// Taken up again, as the SRD lets them be.
let private gathers =
    Regex(
        $@"\b(?:gathers?|collects?|picks?|sweeps?|scoops?|recovers?|retrieves?) (?:up )?{between}(?<thing>caltrops?|ball bearings?)\b(?! (?:from (?:a|that)|that|which)\b)",
        options
    )

/// The words that use a thing up, and the thing as they name it.
let private uses: (string * string * Regex list) list =
    [ "oil",
      @"\boil\b(?![ -]?(?:lamps?|lanterns?|cloths?|jars?|barrels?|casks?|pots?|vats?|paintings?))",
      [ does flings @"oil(?![ -]?(?:lamps?|lanterns?|cloths?|jars?|barrels?|casks?|pots?|vats?|paintings?))"
        does "fills?|refills?|refuels?" @"\w+ with (?:the |some |her |his |their |our |more )?(?:lamp )?oil" ]
      "caltrops", @"\bcaltrops?\b", [ does strews "caltrops?" ]
      "ball bearings", @"\bball bearings?\b", [ does strews "ball bearings?" ]
      "torches",
      @"\btorch(?:es)?\b",
      [ does lights $@"torch(?:es)?{notAgain}"
        Regex(@"\bstrikes? (?:a|another|one) (?:new |fresh )?torch\b", options) ]
      "candles", @"\bcandles?\b", [ does lights $"candles?{notAgain}" ]
      "rations", @"\brations?\b", [ does eats "rations?" ]
      "holy water", @"\bholy water\b", [ does flings "holy water" ]
      "parchment",
      @"\bparchment\b",
      [ does
            "writes?|draws?|sketch(?:es)?|scribbles?"
            @"(?:\w+ )?on (?:(?:a|an|some|her|his|their|our) )?(?:(?:sheet|piece)s? of )?parchment" ] ]

/// Something that the player's words use up.
type private Use =
    {
        Thing: string
        Count: int
        /// "All her oil": as many as the hero has.
        IsAll: bool
        /// The hero named last before it.
        By: CharacterId option
        /// "The torches": they may be some that are here.
        IsThe: bool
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

/// How the words call a thing that a pack holds: "lantern" for its hooded lantern, one torch or more.
let private callOf (thing: string) =
    match uses |> List.tryFind (fun (name, _, _) -> name = thing) with
    | Some(_, called, _) -> called
    | None ->
        let last = Array.last (thing.Split ' ')
        $@"\b(?:[\w-]+ )?{Regex.Escape(last.TrimEnd 's')}s?\b"

let private naming thing (words: string) =
    uses |> List.exists (fun (name, called, _) -> name = thing && Regex.IsMatch(words, called, options))

let private calls (thing: string) (words: string) = Regex.IsMatch(words, callOf thing, options)

/// How many the words between the verb and the thing say, and whether they say all: "both", "two flasks of", "all her".
let private countOf (said: string) =
    let number =
        Regex.Matches(said, $@"(?<![\w-]){Text.number}(?![\w-])", options)
        |> Seq.tryHead
        |> Option.bind (_.Value >> Text.numberOf)

    let isBoth = Regex.IsMatch(said, @"^both\b", options)
    number |> Option.orElse (if isBoth then Some 2 else None), Regex.IsMatch(said, @"^all\b", options)

/// The words without what is said aloud.
let private unspoken (input: string) = Regex.Replace(input, "\"[^\"]*\"|“[^”]*”", "_")

let private sentencesOf (input: string) = Regex.Split(unspoken input, @"(?<=[.!?;])\s+|\n+") |> List.ofArray

/// "Takes both flasks of oil out of her pack", "pulls out a torch": what follows tells what becomes of them. Not out of somebody else's
/// ("Mira's pack").
let private takesOut (called: string) =
    Regex(
        $@"{notDone}\b(?:takes?|pulls?|draws?|gets?|fetch(?:es)?|brings?|digs?|fish(?:es)?|grabs?|removes?|produces?) "
        + $@"(?:out {between}(?:{called})(?: (?:again|from (?:[\w-]+ ){{1,3}}?(?:pack|backpack)\b))*"
        + $@"|{between}(?:{called})(?: again)? (?:out(?! of)|(?:out of|from) (?:[\w-]+ ){{1,3}}?(?:pack|backpack)\b)){elsewhere}",
        options
    )

/// What stands for the things just taken out.
let private them =
    @"(?<them>it|them|both|one|all of (?:it|them)|the (?:flasks?|bottles?|oil|torch(?:es)?|candles?|bags?|lot))"

/// How each is used up once it is out.
let private usesOf (thing: string) =
    match thing with
    | "oil"
    | "holy water" -> Some flings
    | "caltrops"
    | "ball bearings" -> Some strews
    | "torches"
    | "candles" -> Some lights
    | "rations" -> Some eats
    | _ -> None

/// The things taken out of a pack by the words: the words before, how many, and the words after.
let private takenOut (input: string) (called: string) =
    let text = unspoken input

    [ for found in (takesOut called).Matches text do
          let count, isAll = countOf found.Groups["said"].Value
          text[.. found.Index - 1], count, isAll, text[found.Index + found.Length ..] ]

/// "Both", "them": all that were taken out. "One" is one.
let private ofThem (them: string) (count: int option) =
    if them.Equals("one", System.StringComparison.OrdinalIgnoreCase) then
        1
    else
        count |> Option.defaultValue 1

/// "Takes both flasks out of her pack, pours them out and lights them".
let private usedAfter (world: World) (input: string) : Use list =
    [ for thing, called, _ in uses do
          for verbs in usesOf thing |> Option.toList do
              for before, count, isAll, after in takenOut input called do
                  let found = Regex.Match(after, $@"{notDone}\b(?:{verbs}) {them}\b", options)

                  if found.Success && not (isOnlyIf.IsMatch(before + after[.. found.Index])) then
                      { Thing = thing
                        Count = ofThem found.Groups["them"].Value count
                        IsAll = isAll
                        By = lastNamed world before
                        IsThe = false } ]

/// What the words use up. Not what is said aloud or asked.
let private usedIn (world: World) (input: string) : Use list =
    let after = usedAfter world input

    [ yield! after
      for sentence in sentencesOf input do
          if not (sentence.TrimEnd().EndsWith '?') then
              // "Takes a flask of oil out of her pack and throws the oil": that is one use too.
              for thing, called, patterns in
                  uses |> List.filter (fun (thing, _, _) -> after |> List.forall (fun used -> used.Thing <> thing)) do
                  // "Uses the oil from the Burglar's Pack" is one use, whichever pattern sees it.
                  let found = fromPack called :: patterns |> List.collect (_.Matches(sentence) >> List.ofSeq)

                  for found in found |> List.distinctBy _.Index do
                      let said = found.Groups["said"].Value

                      let named, isAll = countOf said

                      let before = sentence[.. found.Index - 1]
                      let after = sentence[found.Index + found.Length ..]

                      let isForAll =
                          thing = "rations" && found.Value.EndsWith "s" && Regex.IsMatch(before, @"\bwe\b", options)

                      let isThe = Regex.IsMatch(said, @"^the\b", options)

                      // "The candles" of an altar, "the torch on the wall": they cost nothing.
                      let isPlaces =
                          isThe
                          && List.contains thing [ "torches"; "candles" ]
                          && (found.Value.EndsWith "s" || isOfPlace.IsMatch after)
                          || List.contains thing [ "torches"; "candles" ]
                             && (isOnFixture.IsMatch after
                                 || found.Value.EndsWith "s"
                                    && Regex.IsMatch(said, @"\bthe\b", options)
                                    && isOfPlace.IsMatch after)

                      if
                          not isPlaces
                          && not (isGot called before)
                          && not (isOnlyIf.IsMatch before)
                          && not (isOfBag thing said (found.Value.TrimEnd()))
                      then
                          { Thing = thing
                            IsThe = isThe
                            IsAll = isAll
                            Count = named |> Option.defaultValue (if isForAll then world.Party.Length else 1)
                            By = lastNamed world before } ]

/// The packs of the party who are here, in a bag too, the user's own first; then those that lie here.
let private packsFor (world: World) (user: CharacterId) =
    let packs =
        world.Items.Values
        |> Seq.filter (fun item -> isLive item && not (Srd.packContents item.Name).IsEmpty)
        |> Seq.map (fun pack -> World.keeperOf world pack, pack)
        |> Seq.toList

    let heroes =
        user :: (world.Party |> List.except [ user ])
        |> List.choose world.Characters.TryFind
        |> List.filter (fun hero -> hero.Location = world.PartyLocation)

    [ for hero in heroes do
          for keeper, pack in packs do
              if keeper = Some hero.Id then
                  pack
      for _, pack in packs do
          if pack.Holder = InLocation world.PartyLocation then
              pack ]

/// Those that are no part of a pack: with somebody of the party, in a bag too, or lying here. Each with who has it.
let private loose (world: World) (thing: string) =
    let rec isHere depth (item: Item) =
        match item.Holder with
        | HeldBy who -> List.contains who world.Party
        | InLocation place -> place = world.PartyLocation
        | InContainer container -> depth < 5 && world.Items.TryFind container |> Option.exists (isHere (depth + 1))

    world.Items.Values
    |> Seq.filter (fun item ->
        isLive item && (Srd.packContents item.Name).IsEmpty && calls thing item.Name && isHere 0 item)
    |> Seq.map (fun item -> World.keeperOf world item, item)
    |> Seq.toList

let private isLoose (world: World) (thing: string) = not (loose world thing).IsEmpty

let private isLooseWith (world: World) (who: CharacterId) (thing: string) =
    loose world thing |> List.exists (fun (keeper, _) -> keeper = Some who)

let private leftIn (world: World) (thing: string) (pack: Item) =
    contents world pack
    |> List.tryPick (fun (name, left) ->
        if name = thing then Some(left |> Option.defaultValue (max 1 pack.Quantity)) else None)
    |> Option.defaultValue 0

let private packsOf (world: World) (who: CharacterId) =
    packsFor world who |> List.filter (fun pack -> World.keeperOf world pack = Some who)

/// So many of the thing out of these packs, one after the other.
let private outOf (world: World) (packs: Item list) (thing: string) (wanted: int) =
    ((wanted, []), packs)
    ||> List.fold (fun (wanted, taken) pack ->
        match min wanted (leftIn world thing pack) with
        | 0 -> wanted, taken
        | count -> wanted - count, taken @ [ pack.Id, count ])
    |> snd

// ---------- A thing of a pack that changes hands ----------

let private gives = "gives?|hands?|pass(?:es)?|lends?|sells?|trades?|swaps?"

/// Somebody told between the verb and the thing: "gives [Mira] a torch". Not the thing itself: "gives the rope a tug".
let private receiver (called: string) =
    let own = between.Replace("(?<said>", "(?:")
    $@"(?!{own}(?:{called})\b)(?<to>(?!(?:it|them|over|up|out|back|and)\b)[\w'’-]+(?: [\w'’-]+){{0,2}}?)"

/// Something that the words give out of a pack.
type private Handed =
    {
        Thing: string
        Count: int
        IsAll: bool
        By: CharacterId option
        /// Who gets it, by the words.
        To: string
    }

/// "The book", "his lamp" are as well something else: these are a pack's when the words say so.
let private isPlainly (thing: string) =
    usesOf thing |> Option.isSome || List.contains thing [ "parchment"; "rope"; "crowbar"; "tinderbox" ]

/// What the words hand over, sell or lend of what packs hold.
let private handedIn (world: World) (input: string) : Handed list =
    [ for thing in Srd.packThings do
          let called = callOf thing
          let ofPack = @"(?: (?:out of|from) (?:[\w'’-]+ ){1,3}?(?:pack|backpack)\b)"

          for sentence in sentencesOf input do
              if not (sentence.TrimEnd().EndsWith '?') then
                  let patterns =
                      [ $@"{notDone}\b(?:{gives}) (?:over )?{between}(?:{called})(?<pack>{ofPack})?(?: over)? to (?<to>[^.;,]+)"
                        $@"{notDone}\b(?:{gives}) {receiver called} {between}(?:{called})\b(?<pack>{ofPack})?{elsewhere}"
                        // With nobody named: "hands over the rope", "sells his rations".
                        $@"{notDone}\b(?:hands? over|gives? up|sells?|trades?|swaps?) {between}(?:{called})\b(?<pack>{ofPack})?{elsewhere}" ]

                  for found in
                      patterns
                      |> List.collect (fun pattern -> Regex.Matches(sentence, pattern, options) |> List.ofSeq)
                      |> List.truncate 1 do
                      let said = found.Groups["said"].Value
                      let before = sentence[.. found.Index - 1]
                      let isOfPack = found.Groups["pack"].Success

                      // "The torch" may be the one that burns.
                      let isUnsure =
                          not (isPlainly thing)
                          || List.contains thing [ "torches"; "candles" ] && Regex.IsMatch(said, @"^the\b", options)

                      if
                          (isOfPack || not isUnsure)
                          // "The end of the rope".
                          && not (Regex.IsMatch(said, "^of\\b", options))
                          && not (isGot called before)
                          && not (isOnlyIf.IsMatch before)
                          && not (isOfBag thing said found.Value)
                      then
                          let count, isAll = countOf said

                          { Thing = thing
                            Count = count |> Option.defaultValue 1
                            IsAll = isAll
                            By = lastNamed world before
                            To = found.Groups["to"].Value }

          let isBag = List.contains thing [ "caltrops"; "ball bearings" ]

          let gathered =
              if isBag then
                  let text = unspoken input

                  [ for found in gathers.Matches text do
                        if calls thing found.Value then
                            text[.. found.Index - 1], None, false, text[found.Index + found.Length ..] ]
              else
                  []

          for before, count, isAll, after in takenOut input called @ gathered do
              let found =
                  [ $@"{notDone}\b(?:{gives}) {them}(?: over)? to (?<to>[^.;,]+)"
                    $@"{notDone}\b(?:{gives}) (?<to>(?!(?:it|them|over|up|out|back)\b)[\w'’-]+(?: [\w'’-]+){{0,2}}?) {them}\b" ]
                  |> List.map (fun pattern -> Regex.Match(after, pattern, options))
                  |> List.tryFind _.Success

              match found with
              | Some found when not (isOnlyIf.IsMatch(before + after[.. found.Index])) ->
                  { Thing = thing
                    Count = ofThem found.Groups["them"].Value count
                    IsAll = isAll
                    By = lastNamed world before
                    To = found.Groups["to"].Value }
              | _ -> () ]

let private givesNow =
    Regex($@"\b(?:{gives}|giving|handing|passing|lending|selling|trading)\b", options)

/// The act that hands it over, of the hero whom the words name.
let private handsOver (handed: Handed) (action: PlannedAction) =
    handed.By |> Option.forall ((=) action.Actor)
    && (calls handed.Thing action.Intent || givesNow.IsMatch action.Intent)

let private singular (thing: string) =
    match thing with
    | "torches" -> "torch"
    | "candles" -> "candle"
    | _ -> thing

/// The thing by itself, with whoever gets it: a hero whom the words name. Anybody else may say no or pay for it, so it is in the giver's
/// hand and the page's answer moves it.
let private asItem (world: World) (giver: CharacterId) (handed: Handed) (count: int) =
    let owner =
        // "To Mira and goes on": the first one named.
        Regex.Split(handed.To, @"\b(?:and|then|for)\b", options)
        |> Array.tryHead
        |> Option.bind (lastNamed world)
        |> Option.filter (fun who ->
            who <> giver
            && world.Characters[who].Life = Alive
            && world.Characters[who].Location = world.Characters[giver].Location)
        |> Option.defaultValue giver

    let name = (singular handed.Thing).Split ' ' |> Array.map Text.capital |> String.concat " "

    match
        World.itemsHeldBy owner world
        |> List.tryFind (fun item -> isLive item && item.Name = name && item.Kind = Gear)
    with
    | Some more -> QuantitySet(more.Id, more.Quantity + count)
    | None ->
        ItemCreated
            { Id = ItemId(Slug.unique (World.idTaken world) (Slug.ofName name))
              Name = name
              Description = ""
              Kind = Gear
              Holder = HeldBy owner
              Quantity = count
              Tags = Set.empty }

/// What the page's acts use up, by the player's own words (`input`) and once an act that names the thing was played: too little is
/// counted rather than too much. A thing that the party has beside the pack goes first, and not by this. Caltrops and ball bearings that
/// are gathered up are in the pack again.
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

    // The hero's own first: a loose one, then their pack's; then anybody's loose one, then a comrade's pack.
    let take (world: World) (used: Use) =
        match actOf used with
        | Some action when not (isStopped action) && not (isLooseWith world action.Actor used.Thing) ->
            let own = packsOf world action.Actor
            let ownLeft = own |> List.sumBy (leftIn world used.Thing)
            let wanted = if used.IsAll && ownLeft > 0 then ownLeft else used.Count

            if ownLeft = 0 && isLoose world used.Thing then
                []
            else
                outOf world (own @ List.except own (packsFor world action.Actor)) used.Thing wanted
                |> List.map (fun (pack, count) -> PackUsed(pack, used.Thing, count))
        | _ -> []

    // One bag of each kind that was used, back in the pack it came from.
    let gathered =
        [ for found in gathers.Matches input do
              let thing =
                  if found.Groups["thing"].Value.ToLowerInvariant().StartsWith "ball" then
                      "ball bearings"
                  else
                      "caltrops"

              for action in played |> List.filter (fun action -> naming thing action.Intent) |> List.truncate 1 do
                  if not (isStopped action) then
                      yield!
                          packsFor world action.Actor
                          |> List.filter (fun pack ->
                              world.PackUsed.TryFind(pack.Id, thing) |> Option.exists (fun used -> used.Count > 0))
                          |> List.truncate 1
                          |> List.map (fun pack -> PackUsed(pack.Id, thing, -1)) ]

    // What was gathered up may be handed on by the same words.
    let now =
        { world with
            PackUsed =
                (world.PackUsed, gathered)
                ||> List.fold (fun used event ->
                    match event with
                    | PackUsed(pack, thing, count) ->
                        used
                        |> Map.change
                            (pack, thing)
                            (Option.map (fun before ->
                                { before with
                                    Count = before.Count + count }))
                    | _ -> used) }

    let handed =
        [ for handed in handedIn world input |> List.distinctBy _.Thing do
              match played |> List.tryFind (handsOver handed) with
              | Some action when not (isStopped action) && not (isLooseWith world action.Actor handed.Thing) ->
                  let own = packsOf now action.Actor
                  let wanted = if handed.IsAll then System.Int32.MaxValue else handed.Count
                  let taken = outOf now own handed.Thing wanted

                  if not taken.IsEmpty then
                      yield! taken |> List.map (fun (pack, count) -> PackTaken(pack, handed.Thing, count))
                      asItem world action.Actor handed (taken |> List.sumBy snd)
              | _ -> () ]

    // "Lights a candle out of his pack and hands it to Mira" is one candle.
    let handedOn =
        usedAfter world input
        |> List.map _.Thing
        |> List.filter (fun thing ->
            handed
            |> List.exists (function
                | PackTaken(_, taken, _) -> taken = thing
                | _ -> false))

    // Two uses of one line may take from one pack: together no more than it has.
    usedIn world input
    |> List.filter (fun used -> not (List.contains used.Thing handedOn))
    |> List.groupBy (fun used -> used.Thing, used.By)
    |> List.collect (fun ((thing, by), uses) ->
        take
            world
            { Thing = thing
              By = by
              IsThe = false
              IsAll = uses |> List.exists _.IsAll
              Count = uses |> List.sumBy _.Count })
    |> List.append (gathered @ handed)

/// A pack of the party had this, and nobody here has one left.
let private isOut (world: World) (user: CharacterId) thing =
    let packs = packsFor world user

    packs
    |> List.exists (fun pack ->
        contents world pack |> List.contains (thing, Some 0)
        // The last one, lit again.
        && not (isBurning world pack thing))
    && not (isLoose world thing)
    && packs
       |> List.forall (fun pack ->
           contents world pack |> List.forall (fun (name, left) -> name <> thing || left = Some 0))

/// What this act would use up, and nobody has. "The torch" may be one that is here.
let private lacks (world: World) (input: string) (action: PlannedAction) =
    usedIn world input
    |> List.filter (fun used ->
        not (used.IsThe && List.contains used.Thing [ "torches"; "candles" ])
        && used.By |> Option.forall ((=) action.Actor)
        && naming used.Thing action.Intent
        && isOut world action.Actor used.Thing)
    |> List.map _.Thing
    |> List.distinct

/// What is done with the light itself: without it there is nothing to do.
let private needsIt =
    Regex(
        @"\b(?:burns?|on fire|sets? fire|alight|ablaze|(?:throws?|hurls?|toss(?:es)?|drops?|gives?|hands?|holds?|waves?|swings?|thrusts?|touch(?:es)?|puts?|uses?|feeds?) (?:it|them|one)|with (?:it|them))\b",
        options
    )

let private isBySide (thing: string) = List.contains thing [ "torches"; "candles"; "rations" ]

/// The line does something else as well, which needs no torch and no food: "and start down the stair", "and sleep". It is played, and
/// `lacking` tells that the rest is not.
let private goesOn (input: string) (thing: string) =
    isBySide thing
    && not (needsIt.IsMatch input)
    && Regex.Split(input.Trim(), @"[.!?;,\n]+\s*|\b(?:and|then|before|while|until)\b", options)
       |> Array.exists (fun part -> Regex.IsMatch(part, @"\b(?!\p{Lu}|\w+ly\b)\w") && not (naming thing part))

/// Why the hero cannot do this act: it uses up a thing that a pack of the party had, and nobody here has one left. No other act is
/// refused for what has gone from a pack.
let refusal (world: World) (actor: Character) (input: string) (action: PlannedAction) : string option =
    let action = { action with Actor = actor.Id }

    // Their own pack had it, and has none: nobody gives away what a comrade has.
    let notToGive =
        handedIn world input
        |> List.filter (fun handed ->
            let own = packsOf world actor.Id

            handsOver handed action
            && own |> List.exists (contents world >> List.contains (handed.Thing, Some 0))
            && own |> List.sumBy (leftIn world handed.Thing) = 0
            && not (isLooseWith world actor.Id handed.Thing)
            && not (gathers.Matches input |> Seq.exists (_.Value >> calls handed.Thing)))
        |> List.map _.Thing

    notToGive @ (lacks world input action |> List.filter (goesOn input >> not))
    |> List.tryHead
    |> Option.map (fun thing -> $"{actor.Name} has no {thing} left")

/// What the played acts of the heroes have not got, though they go on without it: no torch is lit, no food is eaten. An act that needs
/// it was refused. `world`: before the page.
let lacking (world: World) (said: string) (played: PlannedAction list) : string list =
    played
    |> List.filter (fun action -> not action.Kind.IsImpossible && List.contains action.Actor world.Party)
    |> List.collect (lacks world said)
    |> List.filter isBySide
    |> List.distinct

let private source =
    Regex(@"\b(?:out of|from|in|into|inside|to) (?:[\w'’-]+ ){1,3}?(?:packs?|backpacks?)\b", options)

/// The words mean the pack itself, or all that somebody has.
let private namesPack (input: string) =
    Regex.IsMatch(
        source.Replace(unspoken input, ""),
        @"\b(?:packs?|backpacks?|everything|gear|belongings|possessions|equipment|all (?:that )?(?:he|she|they|we|I) (?:has|have|owns?))\b",
        options
    )

/// The answer's changes without what they do to a hero's pack: no words are written over it, for code counts what it holds; and it does not go in
/// the place of a thing out of it that the player's words name. That thing goes, if it is there by itself (`usedUp` made it so), and is not
/// made a second time. `events`: the page's, before the answer; `world`: after them. Gives what stays, and what was left out with the reason.
let keepPacks (world: World) (events: Event list) (input: string) (ops: Op list) : Op list * Rejection list =
    let named = lazy (Srd.packThings |> List.filter (fun thing -> calls thing (unspoken input)))
    let isPack (item: Item) = not (Srd.packContents item.Name).IsEmpty

    let ofHero id =
        world.Items.TryFind id
        |> Option.filter isPack
        |> Option.bind (fun pack ->
            World.keeperOf world pack
            |> Option.filter (fun who -> List.contains who world.Party)
            |> Option.map (fun who -> who, pack))

    let inHand who things =
        things
        |> List.tryPick (fun thing ->
            loose world thing
            |> List.tryPick (fun (keeper, item) -> if keeper = Some who then Some item else None))

    let isMoved (item: Item) =
        ops
        |> List.exists (function
            | TransferItem(id, _) -> id = item.Id
            | _ -> false)

    let moves who things toward =
        inHand who things
        |> Option.filter (fun item -> not (isMoved item) && toward <> Destination(Id.character who))
        |> Option.map (fun item -> TransferItem(item.Id, toward))

    let isOfThing () = not named.Value.IsEmpty && not (namesPack input)

    (([], []), ops)
    ||> List.fold (fun (kept, left) op ->
        let drop why = kept, left @ [ { Op = op; Errors = [ why ] } ]

        let instead why other =
            match other with
            | Some other when not (List.contains other kept) -> kept @ [ other ], left
            | _ -> drop why

        match op with
        | UpdateDescription(EntityRef.Item id, _) when world.Items.TryFind id |> Option.exists isPack ->
            drop "what a pack holds is counted by the rules, and no words are written over it"
        | TransferItem(id, toward) when (ofHero id).IsSome && isOfThing () ->
            let who, pack = (ofHero id).Value
            moves who named.Value toward |> instead $"{pack.Name} stays: only a thing out of it was meant"
        | DestroyItem(id, _) when (ofHero id).IsSome && isOfThing () ->
            drop $"{(snd (ofHero id).Value).Name} stays: only a thing out of it was meant"
        | CreateItem made ->
            events
            |> List.tryPick (function
                | PackTaken(pack, thing, _) when calls thing made.Name ->
                    ofHero pack |> Option.map (fun (who, _) -> who, thing)
                | _ -> None)
            |> function
                | Some(who, thing) ->
                    moves who [ thing ] made.Destination |> instead $"the {thing} are out of the pack already"
                | None -> kept @ [ op ], left
        | _ -> kept @ [ op ], left)
