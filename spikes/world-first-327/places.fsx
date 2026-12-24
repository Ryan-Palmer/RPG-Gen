// #327, the roll with places (docs/design/world-first.md section 14): what code rolls for a story, from #364's tables. No model.
module PlacesRoll

#load "settings.fsx"

open System
open RPGGen.Core
open RPGGen.Core.Tables

/// How many places are put into words before the opening: the start's neighbours and the next nearest. The other 7 of a
/// region of 14 are worded behind the first page.
let placeCount = 7

/// How many people live at them, one to a place. The first is behind the trouble.
let peopleCount = 5

type Person =
    { Name: string
      Pronouns: Pronouns
      Trade: string
      Want: string }

type Roll =
    { /// The model picks the one that suits the world best.
      Troubles: Rows.Threat list
      Things: Rows.Thing list
      Places: Rows.Place list
      /// The first `peopleCount` places have one each, in order.
      People: Person list }

/// A seed that does not change between runs of .NET.
let seedOf (id: string) = id |> Seq.fold (fun total letter -> (total * 31 + int letter) % 1_000_003) 3270

let shuffled (rng: Random) (items: 'a list) =
    let order = List.toArray items
    rng.Shuffle order
    List.ofArray order

/// Four she, four he, one they, shuffled: #323's shares.
let private hand (rng: Random) =
    List.replicate 4 Pronouns.She @ List.replicate 4 Pronouns.He @ [ Pronouns.They ] |> shuffled rng

/// `have`: places the player asked for, which take seats.
let roll (id: string) (repeat: int) (have: int) : Roll =
    let _, settings, needs = Settings.worlds |> List.find (fun (world, _, _) -> world = id)
    let settings, needs = Set.ofList settings, Set.ofList needs
    let fits (row: Rows.Need list) = Rows.allowed row needs

    // By world, so that the 8 plans of a world go through the threats without meeting one twice.
    let threats = Threats.threats |> List.filter (fun row -> fits row.Needs) |> shuffled (Random(seedOf id))
    let family = PeopleNames.families[seedOf id % PeopleNames.families.Length]
    let rng = Random(seedOf id * 100 + repeat)

    let places =
        Places.places
        |> List.filter (fun row -> Rows.suits row.Settings settings && fits row.Needs)
        |> shuffled rng
        |> List.truncate (placeCount - have)

    let trades =
        places
        |> List.fold (fun taken place -> taken @ [ place.Trades |> List.tryFind (fun trade -> not (List.contains trade taken)) |> Option.defaultValue place.Trades.Head ]) []

    let names = Rows.names family |> shuffled rng
    let pronouns = hand rng
    let wants = Wants.wants |> List.filter (fun row -> fits row.Needs) |> shuffled rng

    { Troubles = threats |> List.skip ((repeat - 1) * 3) |> List.truncate 3
      Things = Things.things |> List.filter (fun row -> Rows.suits row.Settings settings && fits row.Needs) |> shuffled rng |> List.truncate peopleCount
      Places = places
      People =
        [ for index in 0 .. (min peopleCount places.Length) - 1 ->
              // The first trade of the place that nobody before has, so that a story never has two camp cooks.
              { Name = names[index]
                Pronouns = pronouns[index]
                Trade = trades[index]
                Want = wants[index].Text } ] }
