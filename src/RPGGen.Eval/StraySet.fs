/// Is someone made without a stat block a person or an animal, and which animal (#319, docs/design/animals.md)?
/// `strays.json` is for wording the two questions and `strays-blind.json` is their gate. The people of the recruit sets
/// (#224) must all stay people. The set files and the scoring here change only in their own commits.
module RPGGen.Eval.StraySet

open System.IO
open System.Text.Json
open RPGGen.Core

type Item =
    {
        Id: string
        Person: Character
        Animal: bool
        /// For an animal, the stat blocks a fair player would accept.
        Blocks: string list
    }

/// Someone as the Resolver makes them with no stat block: only the words differ.
let private commoner name concept visual description =
    let world = Evolve.ofPages [ InviteSet.farm.Value ]

    { world.Characters[CharacterId "old-tam"] with
        Name = name
        Concept = concept
        Visual = visual
        Description = description }

/// The sets name a block by its animal ("Dog").
let private blockOf (animal: string) =
    FSharp.Reflection.FSharpType.GetUnionCases typeof<CompanionCheck.Beast>
    |> Array.tryFind (fun case -> case.Name = animal)
    |> Option.map (fun case -> FSharp.Reflection.FSharpValue.MakeUnion(case, [||]) |> unbox |> CompanionCheck.blockKey)
    |> Option.defaultWith (fun () -> failwith $"no animal '{animal}'")

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Person = commoner (text "name") (text "concept") (text "visual") (text "description")
            Animal =
              match text "label" with
              | "animal" -> true
              | "person" -> false
              | other -> failwith $"""{text "id"}: unknown label '{other}'"""
            Blocks =
              [ for block in entry.GetProperty("blocks").EnumerateArray() -> block.GetString() |> string |> blockOf ] } ]

/// Everyone of the recruit sets but p11, who is a mouse.
let people (folder: string) =
    [ for set in [ "recruit-people"; "recruit"; "recruit-blind" ] do
          for item in RecruitSet.load (Path.Combine(folder, set + ".json")) do
              if (set, item.Id) <> ("recruit-people", "p11") then
                  let known = item.Known

                  { Id = $"{set}:{item.Id}"
                    Person = commoner known.Name known.Concept known.Description known.Description
                    Animal = false
                    Blocks = [] } ]

let setName =
    function
    | None -> Ok "strays"
    | Some "blind" -> Ok "strays-blind"
    | Some "people" -> Ok "people"
    | Some other -> Error $"unknown strays set '{other}' (blind, people)"

/// What was read of someone: an animal or not, and for a labelled animal the block picked.
type Read = { Animal: bool; Block: string option }

type Summary =
    {
        /// Animals read as animals in every repeat.
        Animals: Stats.Ratio
        /// People ever read as an animal.
        FalseAnimals: Stats.Ratio
        /// Animals given an accepted block in every repeat.
        Blocks: Stats.Ratio
        Wrong: string list
    }

let summarise (answers: (Item * Read) list) =
    let items =
        answers
        |> List.groupBy (fun (item, _) -> item.Id)
        |> List.map (fun (_, group) -> fst group.Head, List.map snd group)

    let animals, people = items |> List.partition (fun (item, _) -> item.Animal)
    let read = animals |> List.filter (snd >> List.forall _.Animal)
    let falsely = people |> List.filter (snd >> List.exists _.Animal)

    let fits (item: Item, read: Read list) =
        read
        |> List.forall (fun answer -> answer.Block |> Option.exists (fun key -> List.contains key item.Blocks))

    { Animals = Stats.ratio read.Length animals.Length
      FalseAnimals = Stats.ratio falsely.Length people.Length
      Blocks = Stats.ratio (animals |> List.filter fits |> List.length) animals.Length
      Wrong =
        [ for item, answers in items do
              if answers |> List.exists (fun answer -> answer.Animal <> item.Animal) then
                  $"{item.Id}: read wrong"

              if item.Animal && not (fits (item, answers)) then
                  let picked = answers |> List.map (_.Block >> Option.defaultValue "none") |> List.distinct
                  $"""{item.Id}: block {String.concat "/" picked}""" ] }
