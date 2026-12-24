/// Things the player's line says a hero has (#392, docs/design/refused-acts.md section 2). `Objects.check` refuses an act on
/// one copied thing that nobody here has. This looks at every thing the line puts in a hero's hands and refuses nothing:
/// a claim that is false goes to the writers as a fact. The sheet vouches for most things; the story's own words are asked
/// about the rest, and only a clear FALSE is told, since calling a true claim false costs more than a miss.
module RPGGen.Core.Claims

open System
open System.Text.RegularExpressions

/// A thing the line gives a hero: the hero and the line's own words for it.
type Claim = { Actor: CharacterId; Words: string }

/// What the copied words name. Only a thing is a claim: "her knowledge of magic" is no gear that a hero can lack.
type Sort =
    /// A thing that a person can hold, wear or carry.
    | Thing
    /// A part of the body, a skill, a thought, a feeling, a voice, a place or anything else nobody carries.
    | NotAThing

/// One entry of the copier's reply.
type Copied =
    { Actor: CharacterId
      Words: string
      Sort: Sort }

let things (copied: Copied list) : Claim list =
    copied
    |> List.filter _.Sort.IsThing
    |> List.map (fun entry ->
        { Actor = entry.Actor
          Words = entry.Words })

let private live (item: Item) = not (item.Tags.Contains "destroyed")

/// `name` names the thing whose head noun is `head`: "sword" is met by a Shortsword too, as in the object check.
let private meets (head: Set<string>) (name: string) =
    let inName = Objects.words name

    head
    |> Set.exists (fun word ->
        inName.Contains word
        || ((word.Length >= 4 || word = "bow" || word = "axe") && inName |> Set.exists _.EndsWith(word)))

/// The thing itself is what `head` names: a Shortsword is a sword, Lantern Oil is no lantern.
let private isA (head: Set<string>) (item: Item) =
    let itself = Objects.headWords item.Name

    if item.Kind.IsWeapon then
        itself |> Set.exists (meets head)
    else
        not (Set.intersect head itself).IsEmpty

/// The line calls the thing theirs together ("their rope", "our lantern").
let private shared (input: string) (head: Set<string>) =
    head
    |> Set.exists (fun word ->
        Regex.IsMatch(input, $@"\b(their|our)\s+([a-z'-]+\s+){{0,3}}{Regex.Escape word}\b", RegexOptions.IgnoreCase))

/// What `who` holds, also inside something they hold.
let keptBy (world: World) (who: CharacterId) =
    world.Items.Values
    |> Seq.filter (fun item -> live item && World.keeperOf world item = Some who)
    |> List.ofSeq

/// The claims worth a question, out of the things copied from `input`: the words are in the line, their hero is of the
/// party, can act and is not `refused` (a refused act is told with its own reason and what the hero has), and neither the
/// sheet nor custom (food, clothes, the body, money, ammunition) vouches for the thing. A thing the line gives to several
/// ("their rope") is vouched for by any member's sheet.
let doubtful (world: World) (input: string) (refused: CharacterId list) (claims: Claim list) =
    claims
    |> List.distinct
    |> List.filter (fun claim ->
        match world.Characters.TryFind claim.Actor with
        | Some actor when List.contains actor.Id world.Party && Sheet.canAct actor && Objects.says input claim.Words ->
            let head = Objects.headWords claim.Words

            let holds who = keptBy world who |> List.exists (fun item -> meets head item.Name)

            not head.IsEmpty
            && not (List.contains actor.Id refused)
            && not (Objects.assumed world actor input claim.Words)
            && not (holds actor.Id)
            && not (shared input head && List.exists holds world.Party)
        | _ -> false)

/// The most sentences of the story shown to the question.
let private sentencesShown = 6

/// The words that may show the thing is the hero's: how they look, when that names it, then the newest sentences of the
/// story so far that do, oldest first.
let told (pages: Page list) (actor: Character) (words: string) : string list =
    let head = Objects.headWords words
    let names (text: string) = not (Set.intersect head (Objects.words text)).IsEmpty
    let look = if names actor.Visual then [ $"{actor.Name}: {actor.Visual}." ] else []

    pages
    |> List.collect (fun page -> Regex.Split(page.Narration, @"(?<=[.!?][""'”’]?)\s+") |> List.ofArray)
    |> List.filter names
    |> List.rev
    |> List.truncate sentencesShown
    |> List.rev
    |> List.map _.Trim()
    |> List.append look

/// The hero has the thing in `world`: after the page's ops it may have changed hands.
let holds (world: World) (claim: Claim) =
    keptBy world claim.Actor
    |> List.exists (fun item -> meets (Objects.headWords claim.Words) item.Name)

/// The question's answers.
let answers = [ "FALSE"; "HAS"; "OTHER" ]

/// The share FALSE must hold in every order. Fixed in the design, before any run.
let threshold = 0.8

let isFalse (odds: Map<string, float> option list) = Odds.allAtLeast threshold answers "FALSE" odds

/// Where the thing is, when the players can see it: with another of the party here, or lying here. Nobody outside the
/// party is named, seen or hidden: the note would tell the players who took it.
let private whereSeen (seen: PlayersView.Seen) (claim: Claim) : string option =
    let world = seen.World
    let head = Objects.headWords claim.Words

    let named =
        world.Items.Values
        |> Seq.filter (fun item -> live item && PlayersView.showsItem seen item.Id && isA head item)
        |> List.ofSeq

    let withSomeone =
        named
        |> List.tryPick (fun item ->
            World.keeperOf world item
            |> Option.bind world.Characters.TryFind
            |> Option.filter (fun keeper ->
                keeper.Id <> claim.Actor
                && List.contains keeper.Id world.Party
                && keeper.Location = world.PartyLocation)
            |> Option.map (fun keeper -> $"{keeper.Name} has the {item.Name}"))

    withSomeone
    |> Option.orElseWith (fun () ->
        named
        |> List.tryFind (fun item -> item.Holder = InLocation world.PartyLocation)
        |> Option.map (fun item -> $"the {item.Name} lies here"))

/// A false claim as a plain fact: "Bram has no dagger; Mira has the Dagger".
let fact (seen: PlayersView.Seen) (claim: Claim) : string =
    let name = seen.World.Characters[claim.Actor].Name
    let where = whereSeen seen claim |> Option.map (fun where -> $"; {where}") |> Option.defaultValue ""
    $"{name} has no {Objects.bare claim.Words}{where}"
