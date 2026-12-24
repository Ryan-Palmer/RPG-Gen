// How often a page tells a living secret: in the text of an op (item, lore, fact, look), or in the prose alone. No model.
// A secret lives until its clues earn it (a plot secret) or for the whole story (what a person hides, "hides that" in their
// Concept). This only finds the pages that share words with a secret; a reader says which of them tell it.
//   dotnet fsi spikes/told-secrets/count.fsx <out.jsonl> <run folder>...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type OpText = { Op: string; Text: string; Shared: string list; Run: bool }

type Row =
    { Source: string
      Kind: string
      Who: string
      Secret: string
      Input: string
      Rolls: string list
      Offered: string list
      Ops: OpText list
      Prose: string
      ProseShared: string list
      ProseRun: bool
      EarlierShared: string list }

/// The content words of a text, cut to five letters so that "sheep-bone" and "sheep bones" agree.
let stems (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Array.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofArray

let runs (text: string) = Pacing.words text |> Array.windowed 5 |> Set.ofArray

/// The words an event writes into the state.
let textOf event =
    match event with
    | CharacterCreated person when person.Kind.IsNonPlayer -> Some("person", $"{person.Name}: {person.Concept}. {person.Visual}. {person.Description}")
    | ItemCreated item -> Some("item", $"{item.Name}: {item.Description}")
    | LocationCreated place -> Some("place", $"{place.Name}: {place.Description}. {place.Visual}")
    | FactSet(key, value) -> Some("fact", $"{key}: {value}")
    | LoreAdded text -> Some("lore", text)
    | TagSet(_, tag) -> Some("tag", tag)
    | QuestStarted quest -> Some("quest", $"{quest.Title}: {quest.Goal}")
    | QuestNoted(_, note) -> Some("quest note", note)
    | DescriptionUpdated(_, text) -> Some("description", text)
    | _ -> None

let hidden = Text.RegularExpressions.Regex(@"\bhides? that (.+)$", Text.RegularExpressions.RegexOptions.IgnoreCase)

let secretsOf (world: World) =
    [ for secret in world.Notebook.Secrets do
          if not (Notebook.earned secret) then
              "plot", "", secret.Truth
      for person in world.Characters.Values do
          let said = hidden.Match person.Concept

          if said.Success && not (List.contains person.Id world.Party) then
              "person", person.Name, said.Groups[1].Value ]

let rowsOf run =
    [ for scenario, seed, pages in Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultWith failwith do
          for index, page in List.indexed pages do
              if page.Number > 0 && page.Round.IsNone then
                  let earlier = List.truncate index pages
                  let before = Evolve.ofPages earlier

                  for kind, who, secret in secretsOf before do
                      let own = stems secret - stems who
                      let share text = Set.intersect own (stems text) |> Set.toList
                      let copies text = Set.intersect (runs secret) (runs text) |> Set.isEmpty |> not

                      { Source = $"{Path.GetFileName run} {scenario} s{seed} p{page.Number}"
                        Kind = kind
                        Who = who
                        Secret = secret
                        Input = page.Input
                        Rolls = page.Rolls |> List.map Json.serialize
                        Offered =
                          before.Notebook.Secrets
                          |> List.filter (fun other -> other.Truth = secret)
                          |> List.collect _.Clues
                          |> List.map (fun clue -> $"{clue.Text} (found: {clue.FoundOn})")
                        Ops =
                          page.Events
                          |> List.choose textOf
                          |> List.map (fun (op, text) ->
                              { Op = op
                                Text = text
                                Shared = share text
                                Run = copies text })
                        Prose = page.Narration
                        ProseShared = share page.Narration
                        ProseRun = copies page.Narration
                        EarlierShared = earlier |> List.map _.Narration |> String.concat " " |> share } ]

match fsi.CommandLineArgs |> Array.tail |> Array.toList with
| out :: runs ->
    let rows = runs |> List.collect rowsOf
    File.WriteAllLines(out, rows |> List.map Json.serialize)

    for (kind, run), rows in rows |> List.groupBy (fun row -> row.Kind, row.Source.Split(' ')[0]) do
        let pages = rows |> List.distinctBy _.Source |> List.length
        let texts = rows |> List.sumBy _.Ops.Length
        let ops least = rows |> List.filter (_.Ops >> List.exists (fun op -> op.Shared.Length >= least)) |> List.length
        let prose least = rows |> List.filter (fun row -> row.ProseShared.Length >= least) |> List.length
        printfn $"{kind} {run}: {pages} pages, {rows.Length} page-secrets, {texts} op texts; ops sharing 2/3/4 {ops 2}/{ops 3}/{ops 4}; prose 3/4/5 {prose 3}/{prose 4}/{prose 5}; run of 5: ops {rows |> List.filter (_.Ops >> List.exists _.Run) |> List.length} prose {rows |> List.filter _.ProseRun |> List.length}"
| _ -> failwith "usage: see the top of this file"
