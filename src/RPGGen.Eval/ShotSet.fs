/// The shot lines of saved pages written again by the shot call (#371, docs/design/picture-moment.md section 3). The set
/// `tune` is 40 pages code picks from saved runs; `gate` is every page of the frozen image set, in order, so that each line
/// follows the one before as in play (the marks read 48 of them, `gatePages`).
module RPGGen.Eval.ShotSet

open System
open System.IO
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// The pages of each frozen story that the marks read.
let gatePages = [ 0; 2; 4; 6; 9; 11 ]

/// The runs the wording is tuned on: ordinary dev stories, and fights. Never the frozen stories.
let tuningRuns = [ "20261222-055251-263-time-head"; "20261223-105237-297-combat-clear" ]

/// A page with its story up to it.
type Case =
    { Scenario: string
      Seed: int
      Pages: Page list
      Page: Page }

let private casesOf (scenario: string, seed: int, pages: Page list) =
    pages
    |> List.filter (fun page -> not (String.IsNullOrWhiteSpace page.Narration))
    |> List.map (fun page ->
        { Scenario = scenario
          Seed = seed
          Pages = pages |> List.filter (fun other -> other.Number <= page.Number)
          Page = page })

/// The frozen stories' pages, by story and number.
let gate stories = stories |> List.collect casesOf

/// 4 openings, 26 turn pages and 10 fight rounds, in an order no one chose (a hash of the page's own name). `again`: the
/// next as many, which no wording was tuned on yet (#371's fourth round).
let tuning (again: bool) stories =
    let mixed =
        stories
        |> List.collect casesOf
        |> List.sortBy (fun case ->
            Illustrate.seedOf [ "shots"; case.Scenario; string case.Seed; string case.Page.Number ])

    let take count keep =
        let kept = mixed |> List.filter keep
        (if again then List.skip (min count kept.Length) kept else kept) |> List.truncate count

    take 4 (fun case -> case.Page.Number = 0)
    @ take 26 (fun case -> case.Page.Number > 0 && case.Page.Round.IsNone)
    @ take 10 _.Page.Round.IsSome

type Outcome =
    {
        Scenario: string
        Seed: int
        Page: int
        Round: bool
        /// The saved line: the Resolver's, or the opening's stock one.
        Head: string
        /// The new line; None when the call gave none.
        New: Shot option
        Problem: string option
        /// Party members on the page whom the new line does not name.
        LeftOut: string list
        /// The cast question's answer about the new line (#183).
        Cast: CharacterId list option
        /// Where the new line's picture is set (#373, #374).
        Setting: PictureSetting option
        Seconds: float
        Narration: string
    }

/// Each case's line, in order, with what play asks about it. `write`: the shot call (ShotStep.write); `about`: the cast and
/// setting questions, by the page's number. The line before a page is the one written here for
/// the case before it when that is the same story, so a gate story runs as in play; the tuning pages take the case before
/// whatever its story, so that a distance is barred there too.
let run write about (chained: Case -> Case -> bool) (cases: Case list) (say: string -> unit) =
    cases
    |> TaskSeq.ofList
    |> TaskSeq.scanAsync
        (fun (before: (Case * Outcome) option) (case: Case) ->
            task {
                let world = Illustrate.worldAt case.Pages case.Page.Number

                let seen = PlayersView.worldWith case.Pages case.Page.Events case.Page.Narration world

                let last =
                    before
                    |> Option.filter (fun (earlier, _) -> chained earlier case)
                    |> Option.bind (fun (_, outcome) -> outcome.New |> Option.map _.Shot)

                let! (written: Result<Shot, string>), (seconds: float) = write seen case.Page.Narration last

                let line = written |> Result.toOption
                let shown = Illustrate.shotOf { case.Page with Shot = line } world

                let! (chosen: CharacterId list option), (setting: PictureSetting option) =
                    about case.Page.Number seen shown.Shot

                let outcome =
                    { Scenario = case.Scenario
                      Seed = case.Seed
                      Page = case.Page.Number
                      Round = case.Page.Round.IsSome
                      Head = (Illustrate.shotOf case.Page world).Shot
                      New = line
                      Problem = written |> Result.either (fun _ -> None) Some
                      LeftOut =
                        [ for id in world.Party do
                              match World.tryCharacter id world, line with
                              | Some member', Some shot when not (shot.Shot.Contains member'.Name) -> member'.Name
                              | _ -> () ]
                      Cast = chosen
                      Setting = setting
                      Seconds = seconds
                      Narration = case.Page.Narration }

                say
                    $"{outcome.Scenario} s{outcome.Seed} p{outcome.Page}: {seconds:F2} s {outcome.Problem |> Option.defaultValue String.Empty}"

                return Some(case, outcome)
            })
        None
    |> TaskSeq.toListAsync
    |> Task.map (List.choose (Option.map snd))

type Summary =
    {
        Pages: int
        Failed: int
        SecondsP50: float
        SecondsP95: float
        /// Lines of each distance.
        Distances: Map<string, int>
        /// Lines that leave out a party member.
        LeaveOut: int
    }

let summarise (outcomes: Outcome list) =
    let seconds = outcomes |> List.map _.Seconds

    { Pages = outcomes.Length
      Failed = outcomes |> List.filter _.New.IsNone |> List.length
      SecondsP50 = Stats.percentile 0.5 seconds
      SecondsP95 = Stats.percentile 0.95 seconds
      Distances =
        outcomes
        |> List.choose (fun outcome -> outcome.New |> Option.bind (fun shot -> ShotLine.distanceOf shot.Shot))
        |> List.countBy string
        |> Map.ofList
      LeaveOut = outcomes |> List.filter (fun outcome -> not outcome.LeftOut.IsEmpty) |> List.length }

/// The stories with their new lines in place, a page without one as it was: what `images draw --from` draws.
let redrawn (stories: (string * int * Page list) list) (outcomes: Outcome list) : Scorecard.SavedPage list =
    let lines =
        outcomes
        |> List.choose (fun outcome ->
            outcome.New
            |> Option.map (fun shot -> (outcome.Scenario, outcome.Seed, outcome.Page), (shot, outcome)))
        |> Map.ofList

    [ for scenario, seed, pages in stories do
          for page in pages do
              { Scenario = scenario
                Seed = seed
                Page =
                  match lines.TryFind(scenario, seed, page.Number) with
                  | Some(shot, outcome) ->
                      { page with
                          Shot = Some shot
                          Cast = outcome.Cast
                          Setting = outcome.Setting }
                  | None -> page } ]
