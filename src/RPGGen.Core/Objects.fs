/// The object check (8 Dec): the Interpreter copies the object the player names for an action ("ObjectWords");
/// code refuses the action when the player marks that object as the actor's own and nobody has it.
/// Everyday supplies are assumed (docs/rules-cuts.md); money and ammunition are checked against the sheet.
/// Measured in spikes/phase1/object_check.py before it was built.
module RPGGen.Core.Objects

open System
open System.Text.RegularExpressions

/// Cheap consumables nobody tracks (Ryan, 8 Dec).
let everyday =
    set [ "food"; "bread"; "ration"; "meal"; "water"; "waterskin"; "flask"; "drink"; "wine"; "ale"; "flint"
          "tinder"; "tinderbox"; "bedroll"; "blanket"; "chalk"; "string"; "cup"; "mug"; "pipe"; "tobacco" ]

let private coins =
    set [ "coin"; "silver"; "gold"; "copper"; "gp"; "sp"; "cp"; "purse"; "money"; "payment"; "fee" ]

let private ammunition =
    set [ "arrow"; "bolt"; "quiver"; "ammunition"; "stone"; "bullet"; "needle" ]

/// The body is never missing gear.
let private body =
    set [ "hand"; "arm"; "foot"; "feet"; "head"; "fist"; "finger"; "shoulder"; "back"; "leg"; "eye"; "ear"
          "voice"; "teeth"; "tooth"; "knee"; "elbow"; "palm"; "mouth"; "breath" ]

let private stop =
    set [ "the"; "a"; "an"; "his"; "her"; "their"; "its"; "my"; "our"; "your"; "of"; "from"; "with"; "she"; "he"
          "they"; "some"; "one"; "two"; "three"; "few"; "that"; "this"; "these"; "those"; "is"; "carrying"
          "carries"; "carry"; "keeps"; "own"; "old"; "null" ]

/// Lower-case content words, each also in a naive singular ("arrows" -> "arrow").
let words (s: string) =
    Regex.Matches(s.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.filter (fun w -> w.Length >= 2 && not (stop.Contains w))
    |> Seq.collect (fun w -> if w.EndsWith 's' && w.Length > 3 then [ w; w[.. w.Length - 2] ] else [ w ])
    |> Set.ofSeq

let private live (i: Item) = not (i.Tags.Contains "destroyed")

/// Every word the check accepts at the party's location: what the party carries, what lies here (and inside
/// it), the people here and what they carry, and the place itself with its exits.
let known (w: World) =
    let inside (i: Item) =
        w.Items.Values |> Seq.filter (fun x -> live x && x.Holder = InContainer i.Id) |> Seq.toList

    let withContents (xs: Item list) = xs @ (xs |> List.collect inside)
    let here = w.Locations[w.PartyLocation]
    let people = World.present w

    let items =
        [ for c in people do
              yield! World.itemsHeldBy c.Id w |> List.filter live
          yield! World.itemsAt here.Id w |> List.filter live ]
        |> withContents

    [ yield! items |> List.map _.Name
      yield! people |> List.map _.Name
      here.Name
      here.Description
      yield! here.Exits |> List.map _.Label ]
    |> List.map words
    |> Set.unionMany

/// The player marked the object as the actor's own: "her potion", "with the key", "the horn he carries",
/// "the antidote from his pouch". Objects named without such a cue are usually what the actor acts on.
let cued (input: string) (objectWords: string) =
    let t = input.ToLowerInvariant()
    let o = Regex.Replace(objectWords.ToLowerInvariant().Trim(), @"^(the|a|an|his|her|their|its|my)\s+", "")

    match t.IndexOf o with
    | -1 -> false // not copied from the player's words: never refuse on it
    | i when o.Length = 0 -> false
    | i ->
        let before = t[.. i - 1].Split(' ', StringSplitOptions.RemoveEmptyEntries)
        let last n = before |> Array.skip (max 0 (before.Length - n))
        let after = t[i + o.Length ..]

        (last 1 |> Array.exists (fun x -> [ "his"; "her"; "their"; "my"; "its" ] |> List.contains x))
        || (last 3 |> Array.exists (fun x -> x = "with" || x = "using"))
        || Regex.IsMatch(after, @"^\s+(she|he|they)\s+(is\s+|are\s+)?(carr|keep|hold|ha[sd])")
        // The model often copies the cue along with the object: "the bell she is carrying".
        || Regex.IsMatch(o, @"\b(she|he|they)\s+(is\s+|are\s+)?(carr|keep|hold|ha[sd])")
        || Regex.IsMatch(after, @"^\s+from\s+(his|her|their|my)\s+\w+")

/// Some reason when the action should be refused because the actor lacks the object the player gave them.
let check (w: World) (actor: Character) (input: string) (objectWords: string option) =
    match objectWords |> Option.map _.Trim() with
    | None -> None
    | Some o when o = "" || o.Equals("null", StringComparison.OrdinalIgnoreCase) -> None
    | Some o ->
        let ws = words o

        let ranged () =
            World.itemsHeldBy actor.Id w
            |> List.exists (fun i ->
                match i.Kind with
                | Weapon k -> Srd.tryWeapon k |> Option.exists _.Ranged
                | _ -> false)

        // A word matches a known word, or the end of one ("sword" in "Shortsword", "bow" in "Longbow"; but
        // "crossbow" is not "Longbow").
        let k = known w
        let matches (x: string) = k.Contains x || (x.Length >= 3 && k |> Set.exists (fun y -> y.EndsWith x))

        if ws.IsEmpty || not (cued input o) then None
        elif ws |> Set.exists matches then None
        elif not (Set.intersect ws everyday).IsEmpty || not (Set.intersect ws body).IsEmpty then None
        elif not (Set.intersect ws coins).IsEmpty then
            if actor.Gold > 0 then None else Some $"{actor.Name} has no money"
        elif not (Set.intersect ws ammunition).IsEmpty then
            if ranged () then None else Some $"{actor.Name} has no weapon that shoots {o}"
        else
            Some $"{actor.Name} has no {o}"
