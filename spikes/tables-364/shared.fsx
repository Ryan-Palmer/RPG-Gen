// #364: reading the drafted rows, and the measure of sameness. Used by merge.fsx, write.fsx and sameness.fsx.
module Shared

open System
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions

let folder = ".run/tables-364"
let tables = [ "threats"; "wants"; "secrets"; "manners"; "trades"; "places"; "road"; "camp"; "rumours"; "things" ]

/// A field's words: "" for a missing or null one.
let text (name: string) (row: JsonNode) =
    match row[name] with
    | null -> ""
    | value -> value.ToString()

let list (name: string) (row: JsonNode) =
    match row[name] with
    | :? JsonArray as array -> array |> Seq.choose Option.ofObj |> List.ofSeq
    | _ -> []

let texts name row = list name row |> List.map string

let read (path: string) =
    File.ReadLines path |> Seq.filter (String.IsNullOrWhiteSpace >> not) |> Seq.map (JsonNode.Parse >> nonNull) |> List.ofSeq

/// The words that tell what a row is about.
let subject table row =
    (match table with
     | "threats" -> [ "what"; "driver" ]
     | "trades" -> [ "trade" ]
     | "places" -> [ "name"; "see"; "ask" ]
     | "road" -> [ "text"; "choice" ]
     | "rumours" -> [ "text"; "really" ]
     | "things" -> [ "nature"; "past" ]
     | _ -> [ "text" ])
    |> List.map (fun field -> text field row)
    |> String.concat " "

let private common =
    set ("the and that with from have has had who whose for was were are but not one two its their them they this there been into than then when what which will would only about after before every each other over under nobody somebody anybody someone wants want person thing place never still says said does done being could should more most very also just because where while upon until".Split ' ')

/// Word stems, roughly: long enough to tell, without a common ending.
let stems (value: string) =
    [ for found in Regex.Matches(value.ToLowerInvariant(), "[a-z]+") -> found.Value ]
    |> List.filter (fun word -> word.Length > 3 && not (common.Contains word))
    |> List.map (fun word -> Regex.Replace(word, "(ing|ers|er|ed|es|s)$", ""))
    |> Set.ofList

/// Shared share of two sets (Jaccard).
let overlap one other =
    let all = Set.union one other
    if all.IsEmpty then 0.0 else float (Set.intersect one other).Count / float all.Count
