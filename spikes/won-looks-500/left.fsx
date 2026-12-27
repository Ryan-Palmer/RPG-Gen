// #500: how often a clue stands in the notes of a page and the page leaves it out, by how the party's looks went. No model.
// "Used": the clue check marked it found on that page. It is Gemma's own check, so a miss there counts as left out.
//   dotnet fsi spikes/won-looks-500/left.fsx [sample.md]
#load "second.fsx"

open System
open System.IO
open RPGGen.Core

type Offer =
    { Turn: Saved.Turn
      Looks: string
      Clues: Clue list
      Used: bool }

let whole = [ "bell-"; "greyhollow-"; "compass-" ]

let looksOf (turn: Saved.Turn) =
    match Second.looks turn with
    | [] -> "no look"
    | rolled when List.forall id rolled -> "every look won"
    | rolled when List.contains true rolled -> "one won, one lost"
    | _ -> "every look lost"

let found (world: World) = world.Notebook.Secrets |> List.collect _.Clues |> List.filter _.FoundOn.IsSome |> List.length

let stories = Second.stories "20261223" |> List.filter (fun turns -> not turns.IsEmpty && whole |> List.exists turns.Head.Story.StartsWith)

let offersOf (turns: Saved.Turn list) =
    [ for turn in turns do
          if turn.Page.Round.IsNone && turn.Before.Combat.IsNone && turn.After.Combat.IsNone && turn.Page.Plotted.IsSome then
              let ready = Notebook.cluesOnOffer turn.Before turn.Page.Number

              if not ready.IsEmpty && not (Denials.foundNothing turn.Before turn.Page.Rolls) then
                  let used =
                      ready
                      |> List.exists (fun (place, _) ->
                          turn.After.Notebook.Secrets
                          |> List.tryItem place.Secret
                          |> Option.bind (fun secret -> List.tryItem place.Clue secret.Clues)
                          |> Option.exists (fun clue -> clue.FoundOn = Some turn.Page.Number))

                  { Turn = turn; Looks = looksOf turn; Clues = List.map snd ready; Used = used } ]

let offers = stories |> List.collect offersOf
printfn $"{stories.Length} stories; pages with a clue in the notes {offers.Length}"

for kind, pages in offers |> List.groupBy _.Looks |> List.sortBy fst do
    let leftOut = pages |> List.filter (_.Used >> not) |> List.length
    printfn $"   {kind}: {pages.Length} pages, none of the clues used on {leftOut} ({100 * leftOut / pages.Length}%%)"

// The check on the rule: a clue found on a page must have been ready there by today's rule too.
let marked =
    stories |> List.concat |> List.filter (fun turn -> turn.Page.Plotted.IsSome && found turn.After > found turn.Before)
let known = marked |> List.filter (fun turn -> not (Notebook.cluesOnOffer turn.Before turn.Page.Number).IsEmpty) |> List.length
printfn $"pages with a new find {marked.Length}, with a clue ready by today's rule {known}"

// The same clue left out of won looks again and again in one story.
let again =
    [ for turns in stories do
          yield!
              offersOf turns
              |> List.filter (fun offer -> offer.Looks.Contains "won" && not offer.Used)
              |> List.collect (fun offer -> offer.Clues |> List.map _.Text)
              |> List.countBy id ]

for times, clues in again |> List.countBy (fun (_, times) -> min times 5) |> List.sortBy fst do
    printfn $"   left out of {times} won looks: {clues} clues"

let won = offers |> List.filter (fun offer -> offer.Looks.Contains "won" && not offer.Used)
printfn "clues ready on a left-out page: %A" (won |> List.countBy (fun offer -> offer.Clues.Length) |> List.sortBy fst)

if fsi.CommandLineArgs.Length > 1 then
    let random = Random 501

    let text =
        won
        |> List.sortBy (fun _ -> random.Next())
        |> List.distinctBy _.Turn.Page.Input
        |> List.distinctBy (fun offer -> offer.Turn.Run, offer.Turn.Story)
        |> List.truncate 40
        |> List.mapi (fun index offer ->
            let clues = offer.Clues |> List.map (fun clue -> $"  - {clue.Text}") |> String.concat "\n"
            let rolls = offer.Turn.Page.Rolls |> List.choose (function Checked(who, kind, dc, roll, won) -> Some $"{who} {kind} {roll.Total}/{dc} {won}" | _ -> None) |> String.concat "; "
            $"## {index + 1} {offer.Turn.Run} {offer.Turn.Story} p{offer.Turn.Page.Number} ({offer.Looks})\nINPUT {offer.Turn.Page.Input}\nROLLS {rolls}\nCLUES\n{clues}\nBEAT {offer.Turn.Page.Beat}\n")
        |> String.concat "\n"

    File.WriteAllText(fsi.CommandLineArgs[1], text)
