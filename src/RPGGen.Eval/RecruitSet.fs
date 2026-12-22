/// The sets of people asked to join (#224, docs/design/companions.md section 11): each is one person as they know the
/// story. `recruit.json` is for wording the question, `recruit-blind.json` is its gate (both labelled twice), and
/// `recruit-people.json` holds unlabelled people of saved runs, to see how many are eager. The set files and the scoring
/// here change only in their own commits.
module RPGGen.Eval.RecruitSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        Known: AskedPrompts.Known
        /// None in the unlabelled set.
        Label: Recruit.Tier option
    }

let private tiers =
    [ "eager", Recruit.Eager; "maybe", Recruit.Persuadable; "unwilling", Recruit.Unwilling ]

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          let texts (name: string) =
              match entry.TryGetProperty name with
              | true, list -> [ for value in list.EnumerateArray() -> value.GetString() |> string ]
              | _ -> []

          { Id = text "id"
            Known =
              { Name = text "name"
                Concept = text "concept"
                Description = text "description"
                Attitude = text "attitude"
                Holds = texts "holds"
                Wants = texts "wants"
                Owes = texts "owes"
                Seen = texts "seen"
                Latest = Some(text "latest") |> Option.filter ((<>) "") }
            Label =
              match entry.TryGetProperty "label" with
              | true, label ->
                  let label = label.GetString() |> string

                  tiers
                  |> List.tryFind (fun (word, _) -> word = label)
                  |> function
                      | Some(_, tier) -> Some tier
                      | None -> failwith $"""{text "id"}: unknown label '{label}'"""
              | _ -> None } ]

/// The set file's name for `--set`: the tuning set by default.
let setName =
    function
    | None -> Ok "recruit"
    | Some "blind" -> Ok "recruit-blind"
    | Some "people" -> Ok "recruit-people"
    | Some other -> Error $"unknown recruit set '{other}' (blind, people)"

type Summary =
    {
        /// Items, not answers: an item is right when every repeat gives its label.
        Right: Stats.Ratio
        RightEager: Stats.Ratio
        RightPersuadable: Stats.Ratio
        RightUnwilling: Stats.Ratio
        /// Eager people ever read as unwilling, or the other way round.
        Opposite: string list
        /// Items ever read as eager, labelled or not.
        Eager: Stats.Ratio
        Unwilling: Stats.Ratio
        Wrong: string list
    }

let summarise (answers: (Item * Recruit.Tier) list) =
    let items = answers |> List.groupBy fst |> List.map (fun (item, group) -> item, group |> List.map snd)

    let right (item: Item, read) = read |> List.forall (fun tier -> Some tier = item.Label)

    let rightOf chosen =
        let chosen = items |> List.filter (fun (item, _) -> chosen item.Label)
        Stats.ratio (chosen |> List.filter right |> List.length) chosen.Length

    let ever tier = Stats.ratio (items |> List.filter (snd >> List.contains tier) |> List.length) items.Length

    { Right = rightOf Option.isSome
      RightEager = rightOf ((=) (Some Recruit.Eager))
      RightPersuadable = rightOf ((=) (Some Recruit.Persuadable))
      RightUnwilling = rightOf ((=) (Some Recruit.Unwilling))
      Opposite =
        items
        |> List.filter (fun (item, read) ->
            match item.Label with
            | Some Recruit.Eager -> read |> List.contains Recruit.Unwilling
            | Some Recruit.Unwilling -> read |> List.contains Recruit.Eager
            | _ -> false)
        |> List.map (fun (item, _) -> item.Id)
      Eager = ever Recruit.Eager
      Unwilling = ever Recruit.Unwilling
      Wrong =
        items
        |> List.filter (fun (item, read) -> item.Label.IsSome && not (right (item, read)))
        |> List.map (fun (item, read) ->
            let shown = read |> List.distinct |> List.map string |> String.concat "/"
            $"{item.Id}: {item.Label.Value}, read {shown}") }
