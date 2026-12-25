/// Where the player's own words take the whole party (#435, docs/design/where-the-line-goes.md): two closed questions, asked
/// after the dice and before the Resolver. Their words and limits are those that were measured there; a sure answer becomes
/// a press like the map button's (`PartyMove.typed`), and any other leaves the page as it was.
module RPGGen.Engine.LeaveStep

open System.Threading
open RPGGen.Core
open RPGGen.Engine.Prompts

/// A place that the players know. `Is`: what it is, "" when that says no more than its name.
type Place =
    { Id: LocationId
      Name: string
      Is: string
      IsWay: bool }

/// All that the questions see. `Before`: the end of the last page.
type Line =
    { Here: string
      HereIs: string
      Heroes: string list
      Before: string
      Input: string
      Places: Place list }

type Answer =
    /// They stay.
    | Here
    | To of LocationId
    /// To a place that is not in the list.
    | Elsewhere
    /// Only one of them goes.
    | Parted

let private rule =
    "You help run a D&D storybook game. You read where the heroes are and what their player writes, and say where those words take the whole party. You judge only what the player wants to do now."

let private heroRule =
    "You help run a D&D storybook game. You read where the heroes are and what their player writes, and say whether one of them leaves. You judge only what the player wants to do now."

/// At most six places: those that the line names, then the ways out, then any other that the players know.
let private offered (line: Line) =
    let words = $"-{Slug.ofPlace line.Input}-"

    let named, others =
        line.Places |> List.partition (fun place -> words.Contains $"-{Slug.ofPlace place.Name}-")

    let ways, rest = others |> List.partition _.IsWay
    named @ ways @ rest |> List.truncate 6

let private letters = [ "A"; "B"; "C"; "D"; "E"; "F"; "G"; "H"; "I" ]

/// The answers, each with its letter and its meaning.
let answers (line: Line) =
    [ yield
          Here,
          $"nowhere: they stay at {line.Here}. They talk, look, search, fight or try something there, step closer to something in it, or only plan to go"
      for place in offered line do
          yield To place.Id, (if place.Is = "" then $"to {place.Name}" else $"to {place.Name} ({place.Is})")
      yield
          Elsewhere,
          $"out of {line.Here} to a place that is not named here, or on along a way: further down the stairs, deeper into the woods or the cave"
      yield
          Parted,
          "only one of them goes, and the words have another stay, keep watch, hold the light or do something else" ]
    |> List.mapi (fun index (answer, meaning) -> letters[index], answer, meaning)

let private asked (heroes: string) (line: Line) (question: string) options order =
    String.concat
        "\n"
        [ yield $"The heroes: {heroes}"
          yield $"They are at: {line.Here}. {line.HereIs}"
          yield $"The last page ends: …{line.Before}"
          yield ""
          yield $"The player writes: {line.Input}"
          yield ""
          yield question
          yield! QuestionPrompts.optionLines options order
          yield QuestionPrompts.oneWord order ]

/// The first question.
let whereQuestion (line: Line) (order: string list) =
    let options = answers line |> List.map (fun (letter, _, meaning) -> letter, meaning) |> Map.ofList

    asked (String.concat ", " line.Heroes) line "Where do these words take the whole party?" options order

/// The second, for each hero: asked only when the first sends the party away.
let heroQuestion (line: Line) (hero: string) (order: string list) =
    let others = line.Heroes |> List.except [ hero ] |> String.concat " and "

    let options =
        Map
            [ "YES", $"{hero} goes away from {line.Here}: walks, leads, follows, is led or is carried, with {others}"
              "NO",
              $"the words give {hero} something else to do, such as to keep watch, hold a light, ready a spell, search or talk, while {others} goes; or {hero} only steps closer to something, or tries a door" ]

    asked $"{hero} and {others}" line $"Do these words take {hero} away from {line.Here}?" options order

/// Do the answers that lead away hold 0.9 together, in every order? Which place it is may differ between the orders.
let leads (line: Line) (odds: Map<string, float> option list) =
    let away = answers line |> List.filter (fun (_, answer, _) -> answer.IsTo || answer.IsElsewhere)

    Odds.sharesInEveryOrder (answers line |> List.map (fun (letter, _, _) -> letter)) odds
    |> Option.exists (List.forall (fun share -> away |> List.sumBy (fun (letter, _, _) -> share letter) >= 0.9))

/// Do the words take this hero away?
let heroGoes (odds: Map<string, float> option list) = Odds.allAtLeast 0.7 [ "YES"; "NO" ] "YES" odds

/// The known place that every order gives 0.7; else somewhere that the list does not have.
let aim (line: Line) (odds: Map<string, float> option list) =
    let all = answers line

    Odds.verdict 0.7 (all |> List.map (fun (letter, _, _) -> letter)) odds
    |> Option.bind (fun sure -> all |> List.tryFind (fun (letter, _, _) -> letter = sure))
    |> function
        | Some(_, To place, _) -> PartyMove.Known place
        | _ -> PartyMove.Somewhere

/// The line as the questions see it. None but for two heroes: no other party was measured.
let lineOf (pages: Page list) (seen: PlayersView.Seen) (input: string) : Line option =
    let world = seen.World

    let heroes =
        world.Party |> List.choose world.Characters.TryFind |> List.filter (fun hero -> hero.Life <> Dead)

    match heroes, world.Locations.TryFind world.PartyLocation, List.tryLast pages with
    | [ _; _ ], Some here, Some last ->
        let visited = pages |> Seq.collect _.Events |> Evolve.visited
        let told = last.Narration.Trim()

        Some
            { Here = here.Name
              HereIs = here.Description
              Heroes = heroes |> List.map _.Name
              Before = told.Substring(max 0 (told.Length - 500))
              Input = input
              Places =
                [ for KeyValue(id, place: Location) in world.Locations do
                      if id <> here.Id && not (World.isRoadside world id) then
                          { Id = id
                            Name = place.Name
                            Is = if Slug.samePlace place.Name place.Description then "" else place.Description
                            IsWay = (Travel.maySetOut seen visited id).IsOk } ] }
    | _ -> None

/// Where the words take them, None when that is not sure, and the calls.
let ask (engine: Shared.Engine) (line: Line) (ct: CancellationToken) =
    task {
        let letters = answers line |> List.map (fun (letter, _, _) -> letter)

        let! first =
            Shared.askClosed
                engine
                "leavecheck"
                rule
                letters
                (leads line)
                (whereQuestion line)
                [ letters; List.rev letters ]
                ct

        let whereOdds = first |> List.map fst

        let! heroes =
            if leads line whereOdds then
                line.Heroes
                |> Shared.untilShort (List.forall heroGoes) (fun hero ->
                    task {
                        let! put =
                            Shared.askClosed
                                engine
                                "leavecheck"
                                heroRule
                                [ "YES"; "NO" ]
                                heroGoes
                                (heroQuestion line hero)
                                QuestionPrompts.yesNoOrders
                                ct

                        return List.map fst put, List.map snd put
                    })
            else
                Tasks.Task.FromResult []

        let isSure = not heroes.IsEmpty && heroes |> List.forall (fst >> heroGoes)

        return
            (if isSure then Some(aim line whereOdds) else None),
            Shared.marker "leaveasked" :: List.map snd first @ List.collect snd heroes
    }
