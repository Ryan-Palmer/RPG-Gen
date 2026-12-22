/// The options panel's sets (#298, docs/design/options-panel.md): frozen stories cut at a page, where the panel
/// (OptionStep) and today's suggested moves (#43) each write options, and every option is then played as a full turn.
/// `options.json` is for the wording (its stories are #121's, evals/ask); `options-blind.json` is the gate, its pages
/// picked by a rule (spikes/options-298/freeze.fsx). The set files and the scoring here change only in their own commits.
module RPGGen.Eval.OptionSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Item = { Story: string; Page: int }

let id (item: Item) = $"{item.Story}-p{item.Page}"

/// The set's file and the folder of its stories, for `--set`.
let setName =
    function
    | None -> Ok("options", "ask")
    | Some "blind" -> Ok("options-blind", "options")
    | Some other -> Error $"unknown options set '{other}' (blind)"

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          { Story = entry.GetProperty("story").GetString() |> string
            Page = entry.GetProperty("page").GetInt32() } ]

/// The story as it stood after the item's page.
let storyAt (stories: Store.StoriesRoot) (item: Item) =
    Store.load stories item.Story
    |> Result.bind (fun story ->
        if item.Page < story.Pages.Length then
            Ok
                { story with
                    Pages = List.truncate (item.Page + 1) story.Pages }
        else
            Error $"{id item}: no such page")

/// The two arms: today's three suggested moves (#43), and the panel.
type Arm =
    | Today
    | Panel

/// The arms `--arm` names: one, so that each can run in a lane of its own, or both.
let arms =
    function
    | None -> Ok [ Today; Panel ]
    | Some "today" -> Ok [ Today ]
    | Some "panel" -> Ok [ Panel ]
    | Some other -> Error $"unknown arm '{other}' (today, panel)"

type Option =
    {
        Kind: string
        Words: string
        /// Played as a turn: the reason the game refused it, if it did, and the page's words. None: not played.
        Played: Played option
    }

and Played =
    { Refused: string option
      Narration: string
      Seconds: float }

type Outcome =
    {
        Item: Item
        Arm: Arm
        Options: Option list
        /// The panel's moves that code did not show, each with its reason.
        Dropped: (string * string) list
        Seconds: float
        Error: string option
    }

/// Why the page refused a hero's action: the Interpreter's Impossible, or the rules' refusal of the roll. The DM's own
/// rejected ops do not count: the player never sees them.
let refused (page: Page) =
    let refusedRoll =
        page.Rolls
        |> List.tryPick (function
            | Refused(_, reason) -> Some reason
            | _ -> None)

    page.Actions
    |> List.tryPick (fun action ->
        match action.Kind with
        | Impossible reason -> Some reason
        | _ -> None)
    |> Option.orElse refusedRoll

type Summary =
    {
        Pages: int
        /// Pages with three options.
        Full: Stats.Ratio
        /// Played options the game refused.
        Refused: Stats.Ratio
        Kinds: (string * int) list
        Refusals: string list
        SecondsP50: float
        SecondsMax: float
        Errors: string list
    }

let summarise (outcomes: Outcome list) =
    let options =
        outcomes
        |> List.collect (fun outcome -> outcome.Options |> List.map (fun option -> outcome.Item, option))

    let played =
        options
        |> List.choose (fun (item, option) -> option.Played |> Option.map (fun played -> item, option, played))

    let seconds = outcomes |> List.map _.Seconds

    { Pages = outcomes.Length
      Full =
        Stats.ratio
            (outcomes |> List.filter (fun outcome -> outcome.Options.Length = OptionStep.shown) |> List.length)
            outcomes.Length
      Refused =
        Stats.ratio (played |> List.filter (fun (_, _, played) -> played.Refused.IsSome) |> List.length) played.Length
      Kinds = options |> List.countBy (fun (_, option) -> option.Kind) |> List.sortByDescending snd
      Refusals =
        [ for item, option, played in played do
              match played.Refused with
              | Some reason -> $"{id item} {option.Kind}: {reason}"
              | None -> () ]
      SecondsP50 = Stats.median seconds
      SecondsMax = if seconds.IsEmpty then 0.0 else List.max seconds
      Errors =
        outcomes
        |> List.choose (fun outcome -> outcome.Error |> Option.map (fun error -> $"{id outcome.Item}: {error}")) }
