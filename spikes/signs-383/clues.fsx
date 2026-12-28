// The clues of the notebook (#383): every clue of each story, one for each text, with what the log and the plan have. No model.
//   dotnet fsi spikes/signs-383/clues.fsx <runs folder> <out folder> <first run stamp> <how many> [threads.tsv]
// With threads.tsv: also the clues on offer or found around the first page of each thread that a clue began.
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let runs, out, first, many = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], int fsi.CommandLineArgs[4]

type Seen = { Run: string; Story: string; Page: int; Secret: Secret; Clue: Clue; World: World; Found: bool; Offered: bool }

let clues =
    [ for run, story in Saved.stories runs do
          if String.CompareOrdinal(run, first) > 0 then
              let turns = Saved.turns (run, story)
              // As the clue is first written, with whether a later page finds it.
              let all = [ for turn in turns do for secret in turn.After.Notebook.Secrets do for clue in secret.Clues do turn, secret, clue ]
              for text, these in all |> List.groupBy (fun (_, _, clue) -> clue.Text) do
                  let turn, secret, clue = these.Head
                  { Run = run; Story = $"{story.Scenario}/{story.Seed}"; Page = turn.Page.Number; Secret = secret; Clue = clue; World = turn.After
                    Found = these |> List.exists (fun (_, _, clue) -> clue.FoundOn.IsSome)
                    Offered = these |> List.exists (fun (turn, _, _) -> Notebook.cluesOnOffer turn.After (turn.Page.Number + 1) |> List.exists (fun (_, one) -> one.Text = text)) } ]
    |> List.distinctBy _.Clue.Text

let shuffled = Array.ofList clues
Random(3832).Shuffle shuffled
let named = shuffled |> List.ofArray |> List.mapi (fun index one -> $"C{index + 1:D4}", one)

let block (id, one: Seen) =
    let world = one.World
    let site =
        match one.Clue.Site with
        | AtPlace place -> $"at {World.placeName world place}"
        | WithPerson who -> $"with {world.Characters |> Map.tryFind who |> Option.map _.Name |> Option.defaultValue (Id.character who)}"
        | OnThing thing -> $"on {world.Items |> Map.tryFind thing |> Option.map _.Name |> Option.defaultValue (Id.item thing)}"
        | Anywhere how -> $"anywhere: {how}"
    let log =
        world.Characters.Values
        |> Seq.filter (fun person -> person.Life <> Dead && not (List.contains person.Id world.Party))
        |> Seq.map (fun person -> $"{person.Name} ({person.Concept}; at {World.placeName world person.Location})")
        |> String.concat "; "
    let cast =
        [ match world.Arc with
          | Some arc -> for entry in arc.Cast do if entry.Bound.IsNone && not entry.Kind.IsCastPlace then $"{entry.Name} ({entry.Role})"
          | None -> () ]
        |> String.concat "; "
    $"## {id}\nCLUE: {one.Clue.Text}\nWHERE: {site}\nIT POINTS TO: {one.Secret.Truth}\nL (in the world): {log}\nP (in the plan, not yet met): {cast}\n"

let row (id, one: Seen) =
    let kind = match one.Clue.Site with AtPlace _ -> "place" | WithPerson _ -> "person" | OnThing _ -> "thing" | Anywhere _ -> "anywhere"
    let ofPlan = one.World.Arc |> Option.exists (fun arc -> arc.Beats |> List.exists (fun beat -> beat.Lead = one.Secret.Truth))
    String.concat "\t" [ id; one.Run; one.Story; string one.Page; kind; (if one.Offered then "offered" else "-"); (if one.Found then "found" else "-"); (if ofPlan then "beat" else "own") ]
File.WriteAllLines($"{out}/clues.tsv", named |> List.map row)
for index, part in named |> List.filter (fun (_, one) -> one.Offered) |> List.truncate many |> List.splitInto 2 |> List.indexed do
    File.WriteAllText($"{out}/clues-{index + 1}.md", part |> List.map block |> String.concat "\n")
printfn $"{clues.Length} clues, {clues |> List.filter _.Offered |> List.length} offered, {clues |> List.filter _.Found |> List.length} found"
