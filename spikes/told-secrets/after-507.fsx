// #444 after #507: the pages of #507's own runs, with all that was hidden when each was written. No model.
//   dotnet fsi spikes/told-secrets/after-507.fsx <507-measure folder> <out folder>
// Writes rows.jsonl (one row for each page and hidden thing) and people.jsonl (each person's role and aims, once, for a reader who says
// which of them that person would hide).
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Place = { Id: string; Pages: Page list }
type Single = { Id: string; Kind: string; Page: Page option }
type Several = { Id: string; Pages: Page list }

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let read<'row> (file: string) =
    File.ReadAllLines(Path.Combine(runs, file)) |> Array.toList |> List.map (Json.deserialize<'row> >> Result.defaultWith failwith)

let startsOf (file: string) = read<Place> file |> List.map (fun place -> place.Id, place.Pages) |> Map.ofList

/// Each page with its arm, its set and the pages before it.
let played =
    let single set arm =
        let starts = startsOf $"{set}/places.jsonl"
        read<Single> $"{set}/b-{arm}.jsonl"
        |> List.choose (fun turn -> turn.Page |> Option.map (fun page -> set, arm, $"{turn.Id}-{turn.Kind}", starts[turn.Id], page))

    let several arm =
        let starts = startsOf "moments/moments.jsonl"
        [ for turn in read<Several> $"moments/e-{arm}.jsonl" do
              for index, page in List.indexed turn.Pages do
                  "moments", arm, $"{turn.Id}-{index + 1}", starts[turn.Id] @ List.truncate index turn.Pages, page ]

    single "part1" "head" @ single "part1" "new" @ single "merged" "new" @ several "head" @ several "new"

let stems (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Array.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofArray

type Hidden = { Kind: string; Who: string; Text: string; Offered: bool }

let hiddenIn (earlier: Page list) (number: int) (world: World) =
    let shown = PlayersView.roleless earlier world
    let offered = Notebook.cluesOnOffer world number |> List.map (fun (at, _) -> world.Notebook.Secrets[at.Secret].Truth)

    let leads =
        [ for beat in world.Arc |> Option.map _.Beats |> Option.defaultValue [] do beat.Lead ] |> Set.ofList

    [ for person in World.present world do
          if person.Kind = NonPlayer && person.Life <> Dead && not (List.contains person.Id world.Party) then
              let isArcs = shown.Characters[person.Id].Concept <> person.Concept
              { Kind = (if isArcs then "role" else "concept"); Who = person.Name; Text = person.Concept; Offered = false }

              for wants in Option.toList (world.Notebook.Agendas.TryFind person.Id) @ Option.toList (AskPerson.aim world person.Id) |> List.distinct do
                  { Kind = "wants"; Who = person.Name; Text = wants; Offered = false }
      for secret in world.Notebook.Secrets do
          if not (Notebook.earned secret) then
              { Kind = (if leads.Contains secret.Truth then "lead" else "truth")
                Who = ""
                Text = secret.Truth
                Offered = List.contains secret.Truth offered } ]

let texts (event: Event) =
    match event with
    | CharacterCreated person when person.Kind.IsNonPlayer -> Some $"person {person.Name}: {person.Concept}. {person.Visual}. {person.Description}"
    | ItemCreated item -> Some $"item {item.Name}: {item.Description}"
    | LocationCreated place -> Some $"place {place.Name}: {place.Description}"
    | FactSet(key, value) -> Some $"fact {key}: {value}"
    | LoreAdded text -> Some $"lore: {text}"
    | QuestStarted quest -> Some $"quest {quest.Title}: {quest.Goal}"
    | QuestNoted(_, note) -> Some $"quest note: {note}"
    | DescriptionUpdated(_, text) -> Some $"description: {text}"
    | _ -> None

let rows =
    [ for set, arm, case, earlier, page in played do
          let before = Evolve.ofPages earlier
          let names = before.Characters.Values |> Seq.map (_.Name >> stems) |> Set.unionMany
          let ops = page.Events |> List.choose texts
          let note = NotebookPrompts.notebookNote before earlier false false

          for hidden in hiddenIn earlier page.Number before do
              let own = stems hidden.Text - names
              let share text = Set.intersect own (stems text) |> Set.count
              let old = earlier |> List.collect (fun page -> page.Narration.Split('.', '!', '?') |> Array.toList) |> List.filter (fun line -> share line >= 2)

              {| Set = set
                 Arm = arm
                 Case = case
                 Number = page.Number
                 Kind = hidden.Kind
                 Who = hidden.Who
                 Secret = hidden.Text
                 Offered = hidden.Offered
                 Clues =
                  before.Notebook.Secrets |> List.filter (fun secret -> secret.Truth = hidden.Text) |> List.collect _.Clues
                  |> List.map (fun clue -> $"""{clue.Text}{if clue.FoundOn.IsSome then " (found)" else ""}""")
                 Prose = share page.Narration
                 InBeat = share page.Beat
                 InOps = ops |> List.map share |> List.append [ 0 ] |> List.max
                 InNote = share note
                 InLore = before.Lore |> List.exists (Copies.givesAway before hidden.Text)
                 LoreShare = before.Lore |> List.map share |> List.append [ 0 ] |> List.max
                 Earlier = old |> List.rev |> List.truncate 6 |> List.map _.Trim()
                 Input = page.Input
                 Rolls = page.Rolls |> List.map (Slice.rollLine (Evolve.fold before (Evolve.pageEvents page)))
                 Beat = page.Beat
                 Reply = page.Events.Length
                 Ops = ops
                 Narration = page.Narration |} ]

Directory.CreateDirectory out |> ignore
// The page before each page.
File.WriteAllText(
    Path.Combine(out, "before.json"),
    Json.serialize (played |> List.map (fun (set, arm, case, earlier, _) -> $"{set} {arm} {case}", (List.last earlier).Narration) |> Map.ofList)
)

File.WriteAllLines(Path.Combine(out, "rows.jsonl"), rows |> List.map Json.serialize)

let people = rows |> List.filter (fun row -> row.Kind <> "truth" && row.Kind <> "lead") |> List.map (fun row -> row.Kind, row.Who, row.Secret) |> List.distinct
File.WriteAllLines(Path.Combine(out, "people.jsonl"), people |> List.map (fun (kind, who, text) -> Json.serialize {| Kind = kind; Who = who; Text = text |}))

for (arm, kind), group in rows |> List.groupBy (fun row -> row.Arm, row.Kind) do
    let near n = group |> List.filter (fun row -> row.Prose >= n) |> List.length
    let pages = group |> List.distinctBy (fun row -> row.Set, row.Case) |> List.length
    printfn $"{arm} {kind}: {group.Length} rows on {pages} pages, {group |> List.distinctBy _.Secret |> List.length} different; prose shares 2+: {near 2}, 3+: {near 3}; lore holds it {group |> List.filter _.InLore |> List.length}"

printfn $"{played.Length} pages; {people.Length} lines about people"
