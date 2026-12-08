/// The object check (8 Dec): a small model call copies the object the player names for each actor (the
/// "object words"; Engine/Pipeline.fs); code refuses the action when the player marks that object as the actor's
/// own and nobody has it. The copy is a separate call because inside the Interpreter it shifted roll choices.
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
        // "with the key", "using her rope"; but not bare materials ("with soaked driftwood", story run 8 Dec).
        || Regex.IsMatch(
            t,
            @"\b(with|using)\s+(the|his|her|their|my|its|[a-z]+'s)\s+([a-z'-]+\s+){0,2}" + Regex.Escape o
        )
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

        // The categories go by the head noun, the last content word: "two silver" is money, a "silver dagger" is not.
        let head =
            Regex.Matches(o.ToLowerInvariant(), "[a-z]+")
            |> Seq.map _.Value
            |> Seq.filter (fun x -> x.Length >= 2 && not (stop.Contains x))
            |> Seq.tryLast
            |> Option.map (fun x -> words x)
            |> Option.defaultValue Set.empty

        let is (category: Set<string>) = not (Set.intersect head category).IsEmpty

        if ws.IsEmpty || not (cued input o) then None
        elif ws |> Set.exists matches then None
        elif is everyday || is body then None
        elif is coins then
            if actor.Gold > 0 then None else Some $"{actor.Name} has no money"
        elif is ammunition then
            if ranged () then None else Some $"{actor.Name} has no weapon that shoots {o}"
        else
            let shown = Regex.Replace(o, @"^(the|a|an)\s+", "", RegexOptions.IgnoreCase)
            Some $"{actor.Name} has no {shown}"

/// Weapon words from the SRD list ("crossbow" from "Light Crossbow"), plus the common generic names.
let private weaponWords =
    Srd.weapons
    |> List.map (fun x -> x.Name.ToLowerInvariant().Split(' ') |> Array.last)
    |> List.append [ "sword"; "axe"; "bow"; "knife" ]
    |> Set.ofList

/// The first weapon the player's text names, if any ("Bram fires his crossbow" -> "crossbow").
let weaponNamed (input: string) =
    Regex.Matches(input.ToLowerInvariant(), "[a-z]+")
    |> Seq.map _.Value
    |> Seq.tryFind weaponWords.Contains

/// The object check for one planned action, given the words copied for its actor. The model often leaves the
/// words empty on attacks (confirmation run 8 Dec: "Bram fires his crossbow at the wolf"), so for an attack code
/// looks for a weapon named in the player's text.
let checkAction (w: World) (actor: Character) (input: string) (a: PlannedAction) (objectWords: string option) =
    match objectWords, a.Kind with
    | (None | Some ""), Attack _ -> check w actor input (weaponNamed input)
    | ow, _ -> check w actor input ow

/// The player's text could mark an object as someone's own, so the copy call is worth making. Without a cue
/// `cued` never refuses, so turns without one skip the call.
let mayCue (input: string) =
    Regex.IsMatch(input.ToLowerInvariant(), @"\b(his|her|their|my|its|with|using|carr\w*|keeps?|holds?|has|had)\b")

/// The object words without a leading article or possessive ("his oilskin coat" -> "oilskin coat").
let bare (objectWords: string) =
    Regex.Replace(objectWords.Trim(), @"^(the|a|an|his|her|their|its|my)\s+", "", RegexOptions.IgnoreCase)

/// The player's words may name another's thing: a his, her, their or its just before the object words, with another
/// character here named earlier in the sentence ("Mira asks Old Tam if she can borrow his oilskin coat"; "Hilde asks
/// the goblin lookout to drop its weapon"). Only then is the owner question asked (8 Dec); "Mira unlocks the chest
/// with its key" (a thing, not a person, before "its") and "Ysolde pours holy water from her vial" (nobody else) are
/// checked as before. A name counts in full, by its last word ("Corvo", "Tam") or by any word of four letters or
/// more ("Harbourmaster", "Guard").
let otherOwnerNamed (w: World) (actor: CharacterId) (input: string) (objectWords: string) =
    let lower = input.ToLowerInvariant()
    let o = (bare objectWords).ToLowerInvariant()
    let at = if o = "" then -1 else lower.IndexOf o

    if at < 0 then
        false
    else
        let m = Regex.Match(lower.Substring(0, at), @"\b(his|her|their|its)\s+([a-z'-]+\s+){0,2}$")

        if not m.Success then
            false
        else
            let before = lower.Substring(0, m.Index)

            let tokens (name: string) =
                let parts = name.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Array.toList
                name.ToLowerInvariant() :: (List.tryLast parts |> Option.toList)
                @ (parts |> List.filter (fun p -> p.Length >= 4))

            let here = w.Characters.TryFind actor |> Option.map _.Location

            w.Characters.Values
            |> Seq.filter (fun c -> c.Id <> actor && Some c.Location = here)
            |> Seq.exists (fun c ->
                tokens c.Name |> List.exists (fun t -> Regex.IsMatch(before, @"\b" + Regex.Escape t + @"\b")))

/// The owner question's verdict (spikes/phase1/owner_odds.py: own things 15/15 kept, others' 19/20 found at 0.7):
/// someone else's only when every order gives OTHER at least the threshold, with enough of the odds on the two
/// answers. Missing or thin odds keep the check.
let ownerThreshold = 0.7

let someoneElses (odds: Map<string, float> option list) =
    let other (m: Map<string, float>) =
        let get k = m.TryFind k |> Option.defaultValue 0.0
        let mass = get "OWN" + get "OTHER"
        if mass < 0.5 then None else Some(get "OTHER" / mass)

    let ps = odds |> List.map (Option.bind other)
    not ps.IsEmpty && ps |> List.forall (fun p -> p |> Option.exists (fun p -> p >= ownerThreshold))
