/// Foes who come upon a camp in the wild at night (docs/design/real-dangers.md, slice 4; Ryan, 31 December: "Yes, in the wild"). They wake the
/// party and are seen some way off; from there on they are a danger like any other (`Dangers`): shown, answered, then the blow. Pure.
module RPGGen.Core.Raid

/// Places under the open sky, by the last words of their names. Anything else counts as a place where nobody comes.
let private wild =
    Cues.wholeWords
        [ "woods?"
          "woodland"
          "forest"
          "wilds?"
          "wilderness"
          "grove"
          "glade"
          "clearing"
          "thicket"
          "copse"
          "moors?"
          "heath"
          "marsh(?:es)?"
          "swamp"
          "bog"
          "fens?"
          "hills?"
          "hillside"
          "ridge"
          "crag"
          "cliffs?"
          "ledge"
          "gorge"
          "ravine"
          "canyon"
          "valley"
          "vale"
          "dell"
          "hollow"
          "mountains?"
          "mountainside"
          "beach"
          "shore"
          "shingle"
          "dunes?"
          "desert"
          "plains?"
          "meadows?"
          "camp"
          "campsite"
          "trail" ]

/// Words for a roof, a bed or a street.
let private roofed =
    Cues.wholeWords
        [ "inns?"
          "taverns?"
          @"\w*houses?"
          "homes?"
          "farms?"
          "farmstead"
          "manors?"
          "palace"
          "forts?"
          "fortress"
          "citadel"
          "stronghold"
          "barracks"
          "prison"
          "gaol"
          "jail"
          "hotel"
          "hostel"
          "hospital"
          "library"
          "school"
          "smithy"
          "forge"
          "foundry"
          "workshops?"
          "priory"
          "convent"
          "hermitage"
          "sanctuary"
          "refuge"
          "shelters?"
          "shacks?"
          "hovels?"
          "ships?"
          "boats?"
          "cottages?"
          "cabins?"
          "huts?"
          "lodges?"
          "barns?"
          "stables?"
          "sheds?"
          "mills?"
          "halls?"
          "keeps?"
          "castles?"
          "towers?"
          "temples?"
          "shrines?"
          "chapels?"
          "church(?:es)?"
          "abbey"
          "monastery"
          "cellars?"
          "shops?"
          "rooms?"
          "(?:a|the|our|their|soft|warm) beds?"
          "attics?"
          "roofs?"
          "indoors"
          "inside"
          "towns?"
          "villages?"
          "city"
          "streets?"
          "lanes?"
          "squares?"
          "quays?"
          "docks?"
          "harbou?r" ]

/// Under the ground: no open sky, though its name may have a word of the wild ("Ledge Cave").
let private below =
    Cues.wholeWords [ "caves?"; "caverns?"; "grotto"; "tunnels?"; "mines?"; "crypt"; "tomb" ]

/// What the map knows of the place (`PlaceKind`) does not speak against a camp under the open sky.
let private isOpen (world: World) (place: LocationId) =
    match world.Kinds.TryFind place with
    | Some PlaceKind.Building
    | Some PlaceKind.Town
    | Some PlaceKind.Under
    | Some PlaceKind.Ruin
    | Some PlaceKind.Water -> false
    | Some PlaceKind.Wood
    | Some PlaceKind.Road
    | Some PlaceKind.Camp
    | Some PlaceKind.Height
    | Some PlaceKind.Open
    | Some PlaceKind.Other
    | None -> true

/// Whether the party that lies down here camps in the wild: by a road, or at a place whose name says so and which has no word of a roof.
/// Not a safe place, nor one where work is offered.
let isWild (world: World) =
    match world.Locations.TryFind world.PartyLocation with
    | None -> false
    | Some place ->
        world.Judged.TryFind place.Id <> Some true
        && world.Hubs.TryFind place.Id <> Some true
        && isOpen world place.Id
        && not (roofed.IsMatch place.Name || below.IsMatch place.Name)
        && (World.isRoadside world place.Id
            || (wild.IsMatch place.Name && not (roofed.IsMatch place.Description)))

/// The player's words may take the party to a bed: a roof, or another place by a word of its name that this one's has not
/// ("camp at Cliff Foot" is no Cliff Ledge).
let private goesElsewhere (world: World) (input: string) =
    let wordsOf (place: Location) = Cues.ownNamingWords (place.Name.ToLowerInvariant())

    let here = world.Locations.TryFind world.PartyLocation |> Option.map wordsOf |> Option.defaultValue []

    let said = input.ToLowerInvariant()

    roofed.IsMatch input
    || world.Locations.Values
       |> Seq.exists (fun place ->
           wordsOf place |> List.except here |> List.exists (fun word -> Cues.hasWord word said))

/// One night in so many, while the act has had none.
let private oneIn (difficulty: StoryDifficulty option) =
    match difficulty with
    | Some StoryDifficulty.Gentle -> 6
    | Some StoryDifficulty.Normal -> 4
    | Some StoryDifficulty.Hard
    | None -> 3

/// Who may come this night, thrown as the party lies down (`world`: the state then).
type Raiders = Rng -> World -> NewCharacter list

let nobody: Raiders = fun _ _ -> []

/// The act in play, if a camp may be attacked in it: once an act.
let private act (world: World) =
    world.Arc
    |> Option.filter _.Closed.IsNone
    |> Option.bind StoryArc.current
    |> Option.map _.Number
    |> Option.filter (world.Raided.Contains >> not)

/// The foes who come upon the camp, as strong as a road's (`Road.threatOn`). Nobody on most nights: under a roof or in a safe place, beside a
/// foe, with a hero at 0 hit points, in the same act twice, or where a danger could not begin (`Dangers.mayBegin`).
let raiders (difficulty: StoryDifficulty option) (pages: Page list) (input: string) : Raiders =
    fun rng world ->
        let isDown =
            world.Party
            |> List.choose world.Characters.TryFind
            |> List.exists (fun hero -> hero.Life <> Dead && hero.Hp.Current < 1)

        if
            (act world).IsSome
            && isWild world
            && not (isDown || goesElsewhere world input)
            && Dangers.mayBegin pages world
            && (Encounter.foesAt world world.PartyLocation).IsEmpty
            && rng.Next(oneIn difficulty) = 1
        then
            Road.threatOn rng difficulty world
        else
            []

/// The foes at the camp of a party that has slept `slept` minutes: the rest counts in full, and what is left of the night may be slept
/// afterwards (`World.nightLeft`).
let broken (rng: Rng) (world: World) (slept: int) (foes: NewCharacter list) : Event list =
    let rested = Rest.restFor slept rng world LongRest

    let _, made =
        ((Evolve.fold world rested, []), foes)
        ||> List.fold (fun (there, made) foe ->
            let id = CharacterId(Slug.unique (World.idTaken there) (Slug.ofName foe.Name))
            let events = Decide.newNpc there foe there.PartyLocation id
            Evolve.fold there events, made @ events)

    rested
    @ [ for number in act world |> Option.toList do
            CampRaided number ]
    @ made
