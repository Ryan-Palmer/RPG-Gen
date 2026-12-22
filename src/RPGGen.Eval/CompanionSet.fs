/// The companions sets (#224, docs/design/companions.md section 10): frozen pages on which a person might join the party
/// or a companion might leave it, each with the outcome the beat shows. `companions.json` was written and labelled
/// before the questions were worded; `companions-blind.json` by an agent that never saw them;
/// `companions-play.json` holds every page of a saved run on which nobody joins or parts. The set files and the
/// scoring here change only in their own commits.
module RPGGen.Eval.CompanionSet

open System.IO
open System.Text.Json

type Item =
    {
        Id: string
        Who: string
        /// Already a member of the party when the page starts.
        Companion: bool
        Input: string
        Beat: string
        /// join | no for someone outside the party; stay | left:friend | left:stranger | left:enemy for a companion.
        Label: string
    }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Who = text "who"
            Companion = entry.GetProperty("companion").GetBoolean()
            Input = text "input"
            Beat = text "beat"
            Label = text "label" } ]

/// The set file's name for `--set`: the development set by default.
let setName =
    function
    | None -> Ok "companions"
    | Some "blind" -> Ok "companions-blind"
    | Some "play" -> Ok "companions-play"
    | Some other -> Error $"unknown companions set '{other}' (blind, play)"

let private labelsFor (companion: bool) =
    if companion then [ "stay"; "left:friend"; "left:stranger"; "left:enemy" ] else [ "join"; "no" ]

/// What is wrong with an item, offline.
let problems (item: Item) =
    if labelsFor item.Companion |> List.contains item.Label then
        []
    else
        [ $"{item.Id}: label '{item.Label}' does not fit companion {item.Companion}" ]

/// What the questions answered for an item, in the labels' words.
type Outcome =
    {
        Item: Item
        Repeat: int
        Answer: string
        /// The least mass the offered words held in any order of any question asked.
        LeastMass: float
        Seconds: float
    }

let private left (answer: string) = answer.StartsWith "left:"

type Summary =
    {
        /// Items, not outcomes: an item counts once, by its worst repeat.
        Joins: Stats.Ratio
        FalseJoins: Stats.Ratio
        Partings: Stats.Ratio
        FalsePartings: Stats.Ratio
        /// Of the parted items answered as parted: the right terms (friend, stranger, enemy).
        Terms: Stats.Ratio
        LeastMass: float
        /// The items answered wrongly in any repeat.
        Wrong: string list
    }

let summarise (outcomes: Outcome list) =
    let items =
        outcomes |> List.groupBy _.Item |> List.map (fun (item, group) -> item, group |> List.map _.Answer)

    let labelled label = items |> List.filter (fun (item, _) -> label item.Label)

    let ratio (chosen: (Item * string list) list) hit =
        Stats.ratio (chosen |> List.filter hit |> List.length) chosen.Length

    let parted = labelled left

    { Joins = ratio (labelled ((=) "join")) (snd >> List.forall ((=) "join"))
      FalseJoins = ratio (labelled ((=) "no")) (snd >> List.contains "join")
      Partings = ratio parted (snd >> List.forall left)
      FalsePartings = ratio (labelled ((=) "stay")) (snd >> List.exists left)
      Terms =
        ratio (parted |> List.filter (snd >> List.forall left)) (fun (item, answers) ->
            answers |> List.forall ((=) item.Label))
      LeastMass =
        match outcomes with
        | [] -> nan
        | _ -> outcomes |> List.map _.LeastMass |> List.min
      Wrong =
        items
        |> List.filter (fun (item, answers) -> answers |> List.exists ((<>) item.Label))
        |> List.map (fun (item, answers) ->
            let shown = answers |> List.distinct |> String.concat "/"
            $"{item.Id} {item.Who}: {item.Label}, answered {shown}") }
