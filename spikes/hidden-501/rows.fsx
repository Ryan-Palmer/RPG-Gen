/// #501: the rows of rows.txt, and their words filled in for a place.
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Core.Tables

type Piece = { Seen: string; Closer: string }

type Row =
    { Thing: string
      Who: string
      Why: string
      Spot: string
      Pieces: Map<string, Piece> }

let kinds = [ "THING"; "WRITING"; "TRACKS"; "WORK"; "LIFE"; "STIR" ]

let rows =
    File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "rows.txt")).ReplaceLineEndings("\n").Split "\n== "
    |> Array.skip 1
    |> Array.map (fun block ->
        let lines = block.Trim().Split '\n'
        let after (word: string) = lines |> Array.find _.StartsWith(word + " ") |> _.Substring(word.Length + 1)
        let who = lines[1].Split " | "
        let nature = Things.things |> List.find _.Nature.StartsWith(lines[0].TrimStart('=', ' ')) |> _.Nature

        let piece word =
            match (after word).Split " | " with
            | [| seen; closer |] -> { Seen = seen; Closer = closer }
            | other -> failwith $"{word}: %A{other}"

        let thing = lines |> Array.find _.StartsWith("THING") |> fun line -> { Seen = nature.Substring(0, 1).ToUpper() + nature.Substring 1 + ", " + after "SPOT" + "."; Closer = line.Substring("THING".Length).TrimStart(' ', '|') }

        { Thing = nature
          Who = who[0]
          Why = who[2]
          Spot = after "SPOT"
          Pieces = ("THING", thing) :: (List.tail kinds |> List.map (fun word -> word, piece word)) |> Map.ofList })
    |> List.ofArray

/// The row with its slots filled: two names of one sound that nobody in the world has, and another place of the world.
let fill (rng: Rng) (world: World) (row: Row) =
    let pick (list: 'one list) = list[rng.Next list.Length - 1]
    let family = pick PeopleNames.families |> Rows.names
    let name = pick family
    let other = family |> List.filter (fun one -> one[0] <> name[0]) |> pick

    let place =
        world.Locations.Values
        |> Seq.filter (fun place -> place.Id <> world.PartyLocation)
        |> Seq.map (_.Id >> World.placeName world)
        |> Seq.sort
        |> List.ofSeq
        |> function
            | [] -> None
            | names -> Some(pick names)

    let say (text: string) =
        text.Replace("{name}", name).Replace("{other}", other).Replace("{place}", defaultArg place "the next town")

    { row with
        Who = $"{name}, {row.Who}"
        Why = say row.Why
        Pieces = row.Pieces |> Map.map (fun _ piece -> { Seen = say piece.Seen; Closer = say piece.Closer }) }

/// The turn that a line of a key file names: run, story, page.
let turnsOf (runs: string) (keys: (string * string * int) list) =
    [ for run, wanted in keys |> List.groupBy (fun (run, _, _) -> run) do
          match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) with
          | Error problem -> failwith $"{problem}"
          | Ok stories ->
              for turn in stories |> List.collect (fun story -> Saved.turns (run, story)) do
                  if wanted |> List.contains (run, turn.Story, turn.Page.Number) then
                      (run, turn.Story, turn.Page.Number), turn ]
    |> List.distinctBy fst
    |> Map.ofList
