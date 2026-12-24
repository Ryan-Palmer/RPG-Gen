/// Does a new portrait hold something (#376, docs/design/picture-moment.md B)? Every page copies its portraits, so a weapon
/// in a portrait's hand is in the hand on every page. The question is the one measured on 60 saved portraits (mark 3,
/// spikes/hands-371): it found all 42 full hands, and called half the empty ones full, which costs a second drawing.
module RPGGen.Engine.Hands

open System
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core

/// Looks at a portrait: true when it is to be drawn once more.
type Look = byte array -> CancellationToken -> Task<bool>

/// Nobody looks: every portrait is kept.
let nobody: Look = fun _ _ -> Task.FromResult false

let private rule =
    "You look at pictures from an illustrated storybook and answer questions about what is drawn. Judge only what you can see in the picture."

let private answers = [ "YES"; "NO" ]

let private question (order: string list) =
    let options =
        Map
            [ "YES", "neither hand holds or grips anything; a hand out of sight counts as empty"
              "NO", "a hand holds or grips something, such as a weapon, a shield, a staff, a strap or a tool" ]

    String.Join(
        "\n",
        [ yield "Look at each hand of the person in this picture. Are both hands empty?"
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]
    )

/// Full hands: the two option orders together say NO. No answer in either order is no: a portrait is never drawn again
/// for a silent model.
let full (odds: Map<string, float> option list) =
    Odds.sharesInEveryOrder answers odds
    |> Option.exists (List.averageBy (fun order -> order "YES") >> fun yes -> yes < 0.5)

/// Asks Gemma, once in each order.
let asking (http: HttpClient) (settings: Llm.Settings) : Look =
    fun png ct ->
        QuestionPrompts.yesNoOrders
        |> TaskSeq.ofList
        |> TaskSeq.mapAsync (fun order ->
            task {
                let! odds, _ = Llm.firstWordOddsSeeing http settings "hands" rule [ png ] (question order) answers ct
                return Result.toOption odds
            })
        |> TaskSeq.toListAsync
        |> Task.map full
