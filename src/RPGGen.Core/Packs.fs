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
    | Some pack when count < 0 -> $"{pack.Name}: the {thing} are in it again"
    | None -> $"{count} of the {thing} used up"
    | Some pack ->
        let left = contents world pack |> List.tryPick (fun (name, left) -> if name = thing then left else None)
        $"{pack.Name}: {count} of the {thing} used up, {left |> Option.defaultValue 0} left"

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
    @"(?! (?:from (?:the|a|that)\b(?![\w'’ -]*\bpack\b)|(?:that|which|lying|hanging|standing|taken|found|given|bought|stolen|borrowed|made|out of|of the)\b"
    + @"|(?!(?:and|then)\b)(?:[\w'’-]+ ){1,3}(?:found|bought|gave|took|stole|made|picked|left|dropped|brought|got|sold)\b"
    + @"|(?:back )?(?:in|into|inside|to) (?:[\w'’-]+ ){0,2}(?:packs?|backpacks?|bags?|hands?|pouch|sack|pockets?|chest|box)\b))"

/// Done, or tried: not what is only wished, planned or denied, and no "light" that is a thing ("by the light of a torch"). Not of
/// something from elsewhere.
let private does (verbs: string) (thing: string) =
    Regex(
        $@"(?<!\b(?:not|never|(?<!\b(?:tr(?:y|ies)|attempts?) )to|can|could|will|would|cannot|or|the|a|his|her|their|its|our|by|casts?) |n['’]t )\b(?:{verbs}) {between}(?:{thing})\b{elsewhere}",
        options
    )

let private flings =
    "uses?|throws?|hurls?|toss(?:es)?|lobs?|flings?|smash(?:es)?|pours?|splash(?:es)?|spills?|empt(?:y|ies)|sprinkles?"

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
      "rations", @"\brations?\b", [ does "eats?|shares?|chews?|feeds?|throws?|toss(?:es)?" "rations?" ]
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

let private naming thing (words: string) =
    uses |> List.exists (fun (name, called, _) -> name = thing && Regex.IsMatch(words, called, options))

/// What the words use up. Not what is said aloud or asked.
let private usedIn (world: World) (input: string) : Use list =
    let unspoken = Regex.Replace(input, "\"[^\"]*\"|“[^”]*”", "_")

    [ for sentence in Regex.Split(unspoken, @"(?<=[.!?;])\s+|\n+") do
          if not (sentence.TrimEnd().EndsWith '?') then
              for thing, called, patterns in uses do
                  // "Uses the oil from the Burglar's Pack" is one use, whichever pattern sees it.
                  let found = fromPack called :: patterns |> List.collect (_.Matches(sentence) >> List.ofSeq)

                  for found in found |> List.distinctBy _.Index do
                      let said = found.Groups["said"].Value

                      let named =
                          Regex.Matches(said, $@"(?<![\w-]){Text.number}(?![\w-])", options)
                          |> Seq.tryHead
                          |> Option.bind (_.Value >> Text.numberOf)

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

/// One that is no part of a pack: with somebody of the party who is here, in a bag too, or lying here.
let private isLoose (world: World) (thing: string) =
    let rec isHere depth (item: Item) =
        match item.Holder with
        | HeldBy who -> List.contains who world.Party
        | InLocation place -> place = world.PartyLocation
        | InContainer container -> depth < 5 && world.Items.TryFind container |> Option.exists (isHere (depth + 1))

    world.Items.Values
    |> Seq.exists (fun item ->
        isLive item && (Srd.packContents item.Name).IsEmpty && naming thing item.Name && isHere 0 item)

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

    let take (world: World) (used: Use) =
        match actOf used with
        | Some action when not (isStopped action) && not (isLoose world used.Thing) ->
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

    // Two uses of one line may take from one pack: together no more than it has.
    usedIn world input
    |> List.groupBy (fun used -> used.Thing, used.By)
    |> List.collect (fun ((thing, by), uses) ->
        take
            world
            { Thing = thing
              By = by
              IsThe = false
              Count = uses |> List.sumBy _.Count })
    |> List.append gathered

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
    lacks world input { action with Actor = actor.Id }
    |> List.tryFind (goesOn input >> not)
    |> Option.map (fun thing -> $"{actor.Name} has no {thing} left")

/// What the played acts of the heroes have not got, though they go on without it: no torch is lit, no food is eaten. An act that needs
/// it was refused. `world`: before the page.
let lacking (world: World) (said: string) (played: PlannedAction list) : string list =
    played
    |> List.filter (fun action -> not action.Kind.IsImpossible && List.contains action.Actor world.Party)
    |> List.collect (lacks world said)
    |> List.filter isBySide
    |> List.distinct
