// #327 offline (no model): a try at rolling a world's ingredients by seed, to read whether rolled parts make sense
// together before any design rests on it. The tables are samples, not the final lists.
// Usage: dotnet fsi spikes/world-first-327/roll.fsx <seed> <tags, e.g. city,water> [quiet]
open System

let seed, tags = int fsi.CommandLineArgs[1], fsi.CommandLineArgs[2].Split ',' |> Set.ofArray

/// kind, where it suits, safe, hub, the trades found there
let placeKinds =
    [ "inn", "any", true, true, [ "innkeeper"; "singer"; "carter" ]
      "market", "city,farm,coast", true, true, [ "fishmonger"; "spice seller"; "pickpocket" ]
      "ferry landing", "water,coast", true, true, [ "ferryman"; "rope maker" ]
      "bathhouse", "city", true, true, [ "bath keeper"; "barber" ]
      "mill", "farm,water", true, false, [ "miller"; "carter" ]
      "shrine", "any", true, false, [ "hermit"; "gravedigger" ]
      "glassworks", "city", false, false, [ "glassblower"; "furnace hand" ]
      "quarry", "mountain", false, false, [ "stonecutter"; "surveyor" ]
      "watchtower", "coast,mountain,wild", false, false, [ "lookout"; "deserter" ]
      "flooded cellar", "city,water", false, false, [ "eel catcher"; "smuggler" ]
      "old battlefield", "farm,wild", false, false, [ "bone picker"; "hermit" ]
      "mine shaft", "mountain,under", false, false, [ "miner"; "surveyor" ]
      "mushroom farm", "under", true, false, [ "mushroom grower"; "carter" ]
      "forge hall", "under,mountain", true, true, [ "smith"; "apprentice" ]
      "burned house", "any", false, false, [ "squatter"; "claims clerk" ]
      "lighthouse", "coast", true, false, [ "lamp keeper"; "map maker" ]
      "beehive wood", "wild,farm", true, false, [ "beekeeper"; "trapper" ]
      "underground lake", "under", false, false, [ "eel catcher"; "miner" ] ]
    |> List.filter (fun (_, suits, _, _, _) -> suits = "any" || (suits.Split ',' |> Array.exists tags.Contains))

let odd = [ "half of it is locked up"; "it changed owner last week"; "everyone there is counting something"; "it is far too quiet"; "it is being rebuilt"; "a stranger pays for everything"; "nobody will use the back door"; "it has just been robbed"; "two families share it and do not speak"; "it is older than anything near it" ]
let wants = [ "to get back {thing}"; "to be forgiven by {other}"; "to leave before {other} finds out why"; "to keep {place} from being sold"; "to prove {other} is lying"; "to find out who sent them {thing}"; "to be rid of {other} without harm"; "to finish the work their teacher left at {place}"; "to marry {other}"; "to be paid what {other} owes" ]
let secrets = [ "took {thing} and hid it at {place}"; "is not who they say; {other} knows"; "has been paid to watch {other}"; "caused the trouble at {place}"; "is {other}'s child"; "can not read, and signed something"; "saw what happened at {place} and told nobody"; "serves someone {other} fears" ]
let natures = [ "a plain tool with a name cut in it"; "a letter never sent"; "a key to a door that is gone"; "a shortsword with a mended blade"; "a silver ring worth 25 gp"; "a map with one false road"; "a child's toy"; "a ledger with a page cut out"; "a shield painted over"; "a sealed jar" ]
let terrains = [ "marsh", "wild,farm,water"; "pine hills", "mountain,wild"; "canal banks", "city,water"; "shingle shore", "coast"; "old walls", "city"; "gorge", "mountain"; "deep halls", "under"; "warm springs", "under,mountain"; "orchards", "farm"; "dunes", "coast" ] |> List.filter (fun (_, suits) -> suits.Split ',' |> Array.exists tags.Contains) |> List.map fst
let peoples = [ "human", 6; "dwarf", 2; "elf", 1; "halfling", 2; "gnome", 1; "half-orc", 1; "tiefling", 1 ] |> List.collect (fun (kind, share) -> List.replicate share kind)
let pronouns = [ "she"; "she"; "she"; "she"; "he"; "he"; "he"; "he"; "they" ]
let starts = "Al Bar Bel Bre Cor Dag Dor Ed El Fen Gar Gis Had Hel Ib Is Jor Kes Lor Mar Mel Nor Od Os Per Quil Ros Sab Tam Tor Ul Var Wen Yor Zel".Split ' '
let ends = "a an ard as bert da den dis dra eth fred gar go ic id iel in is ka la lin lo mar mund na nor o ra ric ro sa sten ta tha vin wen win wyn".Split ' '

let roll (seed: int) =
    let rng = Random seed
    let some count (list: 'a list) = let all = List.toArray list in rng.Shuffle all; all |> Array.truncate count |> List.ofArray
    let one (list: 'a list) = list[rng.Next list.Length]
    let hubs, others = placeKinds |> List.partition (fun (_, _, _, hub, _) -> hub)
    let places = some 2 hubs @ some 4 others
    let names = List.init 7 (fun _ -> starts[rng.Next starts.Length] + ends[rng.Next ends.Length])
    let things = some 3 natures
    let odds = some places.Length odd
    // Ways: every place joins one made before it, then two more, so there is mostly a second way round.
    let kindOf index = (let (kind, _, _, _, _) = places[index] in kind)
    let ways = [ for index in 1 .. places.Length - 1 -> rng.Next index, index ] @ [ for _ in 1..2 -> (let a = rng.Next places.Length in a, (a + 1 + rng.Next(places.Length - 1)) % places.Length) ] |> List.map (fun (a, b) -> min a b, max a b) |> List.distinct
    let homes = places @ [ one places ]
    let wantKinds, secretKinds = some 7 wants, some 7 secrets
    let fill who (words: string) =
        words.Replace("{other}", one (names |> List.except [ who ])).Replace("{thing}", one things)
             .Replace("{place}", (let (kind, _, _, _, _) = one places in "the " + kind))
    let people =
        List.zip names homes |> List.mapi (fun index (name, (kind, _, _, _, trades)) ->
            $"{name} ({one pronouns}), {one peoples} {one trades} at the {kind}. Wants {fill name wantKinds[index]}. Secret: {fill name secretKinds[index]}.")
    let reach index = ways |> List.choose (fun (a, b) -> if a = index then Some(kindOf b) elif b = index then Some(kindOf a) else None) |> String.concat ", "
    places |> List.mapi (fun index (kind, _, safe, hub, _) -> $"""the {kind}: {one terrains}; {odds[index]}; ways to {reach index}{(if safe then "" else " [dangerous]")}{(if hub then " [hub]" else "")}"""), people, things, wantKinds, secretKinds

let places, people, things, _, _ = roll seed
printfn $"SEED {seed}"
for line in places do printfn $"  {line}"
for line in people do printfn $"  {line}"
for line in things do printfn $"  {line}"
let many = List.init 300 roll
let share pick = (let sets = many |> List.map (pick >> Set.ofList) in [ for i in 0 .. 299 do for j in i + 1 .. 299 -> float (Set.intersect sets[i] sets[j]).Count ] |> List.average)
let kinds = share (fun (places, _, _, _, _) -> places |> List.map (fun (line: string) -> line.Split(':')[0]))
let shared = share (fun (_, _, _, wants, _) -> wants), share (fun (_, _, _, _, secrets) -> secrets), share (fun (_, _, things, _, _) -> things)
printfn $"Two worlds share: {kinds:F1} of 6 places (from {placeKinds.Length} kinds), wants and secrets of 7 and things of 3: {shared}"
