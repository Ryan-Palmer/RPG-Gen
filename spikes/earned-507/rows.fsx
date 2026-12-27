// The rows of count.fsx, for the scripts that read them (#507).
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type PageRow =
    { Number: int
      Input: string
      Rolls: string list
      Kinds: string list
      /// Shown as earned in the Resolver's notes on this page.
      Shown: bool
      Round: bool
      Shared: string list
      /// The build asks for a spoken answer (#379), and one was given.
      Answers: bool
      Replied: bool
      /// Lore, facts and other texts of ops that share two or more words with the truth.
      Kept: string list
      Summary: string
      Beat: string
      Page: string }

type Row =
    { Run: string
      Story: string
      Truth: string
      /// The truth is an arc beat's lead (code's own copy, #380), not the plotter's.
      Lead: bool
      Clues: string list
      Earned: int
      Last: int
      Pages: PageRow list }

let read (path: string) : Row list =
    File.ReadAllLines path
    |> Array.toList
    |> List.filter ((<>) "")
    |> List.map (fun line ->
        match Json.deserialize<Row> line with
        | Ok row -> row
        | Error problem -> failwith $"{path}: {problem}")

/// The turn pages that a reader gets.
let turns (row: Row) =
    row.Pages |> List.filter (fun page -> page.Number >= row.Earned && not page.Round) |> List.truncate 5

/// A build where people answer aloud (#379).
let answersAloud (row: Row) = row.Pages |> List.exists (fun page -> page.Shown && page.Answers)

let private plain (text: string) = Pacing.words text |> String.concat " "

/// The page put the whole truth into the lore.
let inLore (row: Row) (page: PageRow) = page.Kept |> List.exists (fun text -> (plain text).Contains(plain row.Truth))

/// A roll of the page was won ("true") or lost ("false").
let rolled (success: string) (page: PageRow) =
    page.Rolls |> List.exists (fun roll -> roll.Contains("\"success\":" + success))
