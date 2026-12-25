// #482 (docs/design/another-story.md): the worlds, and what the runner and the scorer both need.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json.Nodes
open RPGGen.Core
open RPGGen.Engine

let text (name: string) (node: JsonNode) = (nonNull node[name]).ToString()
let heroes = [ Samples.compass; Samples.drownedBell; Samples.greyhollow ] |> List.collect _.Party

/// A file's worlds. A hero has the abilities, skills and gear of a sample hero of the class: only the words are the world's.
let worldsOf (file: string) : (string * Setup.OpeningSpec) list =
    [ for node in (nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, file))))).AsArray() |> Seq.choose Option.ofObj do
          text "Id" node,
          { Samples.compass with
              Bible =
                  { Title = text "Title" node; Genre = text "Genre" node; Tone = text "Tone" node; Magic = text "Magic" node
                    Limits = text "Limits" node; ArtStyle = text "ArtStyle" node }
              StartName = text "StartName" node
              StartDescription = text "StartDescription" node
              StartVisual = text "StartVisual" node
              Weather = text "Weather" node
              Party =
                  [ for hero in (nonNull node["Party"]).AsArray() |> Seq.choose Option.ofObj do
                        let like = heroes |> List.find (fun known -> known.Class = text "Class" hero)
                        { like with
                            Name = text "Name" hero; Concept = text "Concept" hero
                            Visual = text "Visual" hero; Description = text "Description" hero } ] } ]

/// Used in #327 (step 1), and by nobody before step 2.
let usedWorlds, newWorlds = worldsOf "../world-first-327/worlds2.json", worldsOf "worlds.json"

/// `Told`: how many stories the plan was told of, or picked against. `Kind`: what code picked (K). `Block`: what was added.
type Draft =
    { World: string; Arm: string; Story: int; Told: int; Kind: string option; Block: string; Seconds: float
      Arc: Arc option; Error: string option }

type Saved = { World: string; Repeat: int; Arm: string; Arc: Arc option }

let readLines<'T> (file: string) =
    File.ReadAllLines file |> Array.toList |> List.map (Json.deserialize<'T> >> Result.defaultWith failwith)

/// The stories that step 1 tells of: today's plans 1 to 4 of each used world, from #327's last run.
let savedPlans (runs: string) (world: string) : Arc list =
    readLines<Saved> (Path.Combine(runs, "20261224-183022-327-places-gate", "drafts.jsonl"))
    |> List.filter (fun plan -> plan.World = world && plan.Arm = "H" && plan.Repeat <= 4)
    |> List.sortBy _.Repeat
    |> List.choose _.Arc

/// A stable number for a name, whatever the machine.
let seedOf (id: string) = id |> Seq.fold (fun total letter -> (total * 31 + int letter) % 1_000_003) 4820

// ---------- What is added to today's request ----------

/// A plot in one line: what it is about, who is behind it (never by name) and its last danger.
let plotLine (arc: Arc) =
    let last = (List.last arc.Acts).Front
    let behind =
        last.Owner
        |> Option.bind (fun owner -> arc.Cast |> List.tryFind (fun entry -> entry.Key = owner))
        |> Option.map (fun entry -> entry.Role.Trim().TrimEnd '.')
        |> Option.defaultValue "nobody"
    let wants = if last.Wants.Trim() = "" then "" else $": {last.Wants.Trim().TrimEnd '.'}"
    $"{arc.Throughline.Trim()} Behind it: {behind}. The last danger: {last.Name}{wants}."

/// T.
let toldBlock (stories: Arc list) =
    [ yield "\n\nSTORIES ALREADY TOLD IN THIS WORLD:"
      yield! stories |> List.mapi (fun index arc -> $"{index + 1}. {plotLine arc}")
      yield ""
      yield "Write another story. Its trouble, the one behind it and its last danger are of another kind than in every story above, and it does not turn on the same thing. The world, the place and the party stay the same." ]
    |> String.concat "\n"

/// K.
let kindBlock (kind: string) = $"\n\nThe trouble at the heart of this story is {kind}."

/// A kind that no story here has had, nor one alike to it (Sequel.pick's rule).
let pickKind (id: string) (had: string list) =
    let alike = [ "a curse or the restless dead"; "a forbidden rite" ]
    let out = if List.exists (fun kind -> List.contains kind had) alike then had @ alike else had
    let left = match List.except out Sequel.threats with [] -> Sequel.threats | left -> left
    left[seedOf id % left.Length]
