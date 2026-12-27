/// The land question (#334, docs/design/jobs-in-play.md section 4): which of the seven lands does a town lie in? One yes or
/// no for each, so a port under a cliff can have two. Code deals the town's jobs from the rows that suit them.
module RPGGen.Engine.LandPrompts

open System
open RPGGen.Core.Tables

/// The lands, in the order that code asks them.
let lands =
    [ Rows.Setting.City
      Rows.Setting.Coast
      Rows.Setting.Water
      Rows.Setting.Farm
      Rows.Setting.Mountain
      Rows.Setting.Under
      Rows.Setting.Wild ]

/// A land, as the question names it.
let words (land: Rows.Setting) =
    match land with
    | Rows.Setting.City -> "a big town or city with many streets, or a quarter of one"
    | Rows.Setting.Coast -> "the sea: a shore, a harbour or an island"
    | Rows.Setting.Water -> "a river, a lake or a marsh"
    | Rows.Setting.Farm -> "farm land: fields, orchards or herds"
    | Rows.Setting.Mountain -> "mountains or steep high hills"
    | Rows.Setting.Under -> "places under the ground: mines, caves or tunnels"
    | Rows.Setting.Wild -> "wild land that nobody farms: forest, moor or desert"

let rule =
    "You help run a D&D storybook game. You read the description of a place and say what land is there. Go by what the description says or plainly shows; do not guess at what might lie further off."

let question (name: string) (description: string) (land: Rows.Setting) (order: string list) =
    let options =
        Map [ "YES", "the description says or plainly shows it"; "NO", "the description does not show it" ]

    String.concat
        "\n"
        [ yield $"Place: {name}. {description}"
          yield $"Is this there, in the place or right beside it: {words land}?"
          yield! order |> List.map (fun word -> $"{word}: {options[word]}")
          yield $"""Answer with one word: {String.Join(", ", order)}.""" ]
