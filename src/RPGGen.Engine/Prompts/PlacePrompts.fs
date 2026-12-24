/// What is asked once about a new place (#349, docs/design/map.md section 9).
module RPGGen.Engine.PlacePrompts

open System
open RPGGen.Core

let kindRule =
    "You help run a D&D storybook game. You tell what a place is, so that the map can draw it. Judge by what the words say is there."

/// Each answer word, the kind it means and what it covers. No two words begin with the same two letters: the odds are read
/// from the first piece of a word, which must be two letters or more (Llm.parseOdds). So it is STREETS and not TOWN, which
/// the model writes as "T" and "OWN": its odds were lost (#349).
let private kinds =
    [ "BUILDING",
      PlaceKind.Building,
      "a building above the ground, also one at the water or a cliff, or a room or door of one"
      "STREETS", PlaceKind.Town, "a town or village, or a street, alley, market or docks in one"
      "WOOD", PlaceKind.Wood, "among trees: a wood, a thicket, an orchard"
      "UNDER",
      PlaceKind.Under,
      "under the ground or inside rock: a cave, a cellar, a mine, a tunnel, or a stair or room down there"
      "RUIN", PlaceKind.Ruin, "a broken or fallen building above the ground"
      "WATER", PlaceKind.Water, "at or on water: a shore, a river, a canal, a pier, a boat"
      "ROAD", PlaceKind.Road, "a road, a path or a bridge, also along a cliff or the water"
      "CAMP", PlaceKind.Camp, "a camp, or a sheltered spot to sleep in the open"
      "HEIGHT", PlaceKind.Height, "a cliff, a ledge, a hill, a mountain"
      "OPEN", PlaceKind.Open, "open ground: a field, a garden, a moor, a marsh"
      "OTHER", PlaceKind.Other, "not a place but a thing or a creature, or the words do not tell" ]

let kindWords = kinds |> List.map (fun (word, _, _) -> word)

let kindOf = kinds |> List.map (fun (word, kind, _) -> word, kind) |> Map.ofList

let kindQuestion (name: string) (description: string) (order: string list) =
    let covers = kinds |> List.map (fun (word, _, covers) -> word, covers) |> Map.ofList

    String.concat
        "\n"
        [ yield $"Place: {name}. {description}"
          yield "What is this place?"
          yield! order |> List.map (fun word -> $"{word}: {covers[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]
