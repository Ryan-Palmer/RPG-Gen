// #444: pages that may tell what a person hides, with every text of the page and which step was shown the secret. No model.
// Three places hold it: a Concept that says "hides that" (or so) and is not the arc's; an arc-made person's Concept (their role); a plot
// secret that names a person here. This only finds the pages that share words with the secret: a reader says which of them tell it.
//   dotnet fsi spikes/told-secrets/people.fsx <runs folder> <first day, yyyymmdd> <out.jsonl> [more]
// more: only the arc's people whose role gives something away in words that the first list has not (smugglers, thieves, corrupt officials).
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs, since, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

/// The content words of a text, cut to five letters so that "sheep-bone" and "sheep bones" agree.
let stems (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Array.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofArray

let hides = Regex(@"\b(?:hides?|hiding) (?:that|how|the|a|an|his|her|their)\b.*$", RegexOptions.IgnoreCase)
let secretive = Regex(@"\b(secret|hidden|debt|hiding|stolen|disgraced|traitor|spy|impostor|pretend\w*|disguis\w*)\b", RegexOptions.IgnoreCase)

let moreWords =
    Regex(@"\b(smuggl\w*|thie\w*|corrupt|illicit|illegal|forbidden|lookout|bribes?|claiming|debts|indebted|contraband|bandit|raiders|criminal)\b", RegexOptions.IgnoreCase)

let more = fsi.CommandLineArgs.Length > 4

/// Does the role give something away?
let givesAway (role: string) = if more then moreWords.IsMatch role && not (secretive.IsMatch role) else secretive.IsMatch role

type Hidden = { Kind: string; Who: string; Text: string }

let hiddenIn (earlier: Page list) (world: World) =
    let shown = PlayersView.roleless earlier world

    [ for person in World.present world do
          if person.Kind = NonPlayer && not (List.contains person.Id world.Party) then
              let arcs = shown.Characters[person.Id].Concept <> person.Concept
              let said = hides.Match person.Concept

              if arcs && givesAway person.Concept then
                  { Kind = "role"; Who = person.Name; Text = person.Concept }
              elif not arcs && said.Success then
                  { Kind = "concept"; Who = person.Name; Text = said.Value }
      for secret in world.Notebook.Secrets do
          if not (Notebook.earned secret) then
              match world.Characters.Values |> Seq.tryFind (fun person -> person.Kind = NonPlayer && PlayersView.named person.Name secret.Truth) with
              | Some person -> { Kind = "truth"; Who = person.Name; Text = secret.Truth }
              | None -> () ]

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

let turns =
    [ for run, story in Saved.stories runs do
          if run.CompareTo since >= 0 then
              yield! Saved.turns (run, story) |> List.filter _.Page.Round.IsNone ]
    |> List.map (fun turn -> turn, hiddenIn turn.Earlier turn.Before)

/// Every page with a secret; `Near`: it shares two words with the page or its beat.
let rows =
    [ for turn, hidden in turns do
          for secret in hidden do
              let names = turn.Before.Characters.Values |> Seq.map (_.Name >> stems) |> Set.unionMany
              let own = stems secret.Text - names
              let share text = Set.intersect own (stems text) |> Set.count
              let ops = turn.Page.Events |> List.choose texts
              let prose = share turn.Page.Narration

              {| Run = turn.Run
                 Story = turn.Story
                 Page = turn.Page.Number
                 Kind = secret.Kind
                 Who = secret.Who
                 Secret = secret.Text
                 Words = own.Count
                 Near = prose >= 2 || share turn.Page.Beat >= 2 || ops |> List.exists (fun op -> share op >= 2)
                 Prose = prose
                 BeatShare = share turn.Page.Beat
                 OpShare = ops |> List.map share |> List.append [ 0 ] |> List.max
                 // A telling word of the secret in the note the Resolver was given beside its state (scene question, aims, clues).
                 Noted =
                   (let note = NotebookPrompts.notebookNote turn.Before turn.Earlier false false

                    (if more then moreWords else secretive).Matches secret.Text
                    |> Seq.map _.Value.ToLowerInvariant()
                    |> Seq.filter (fun word -> not (List.contains word [ "secret"; "hiding"; "hidden" ]))
                    |> Seq.exists (fun word -> note.ToLowerInvariant().Contains word))
                 Input = turn.Page.Input
                 Rolls = turn.Page.Rolls |> List.map (Slice.rollLine turn.After)
                 Clues =
                   turn.Before.Notebook.Secrets
                   |> List.filter (fun other -> other.Truth = secret.Text)
                   |> List.collect _.Clues
                   |> List.map (fun clue -> $"{clue.Text} (found: {clue.FoundOn})")
                 // What the storyteller's slice said that shares words with it, before this page.
                 Slice =
                   [ yield! turn.Before.Lore
                     for KeyValue(key, value) in turn.Before.Facts -> $"{key} = {value}"
                     for person in World.present turn.Before -> $"{person.Name}: {person.Description}" ]
                   |> List.filter (fun line -> share line >= 2)
                 // What earlier pages told that shares words with it.
                 Before =
                   [ for page in turn.Earlier do
                         for sentence in Regex.Split(page.Narration, @"(?<=[.!?”])\s+") do
                             if share sentence >= 2 then
                                 $"p{page.Number}: {sentence}" ]
                   |> List.rev
                   |> List.truncate 6
                 Beat = turn.Page.Beat
                 Ops = ops
                 Narration = turn.Page.Narration |} ]

File.WriteAllLines(out, rows |> List.map Json.serialize)
let held = turns |> List.filter (snd >> List.isEmpty >> not) |> List.length
printfn $"{turns.Length} turn pages, {held} with a secret of a person; {rows.Length} rows, {rows |> List.filter _.Near |> List.length} near"

for kind, rows in rows |> List.groupBy _.Kind do
    let stories = rows |> List.distinctBy (fun row -> row.Run, row.Story) |> List.length
    let pages = rows |> List.distinctBy (fun row -> row.Run, row.Story, row.Page) |> List.length
    let secrets = rows |> List.distinctBy _.Secret |> List.length
    printfn $"{kind}: {rows.Length} rows on {pages} pages of {stories} stories, {secrets} different secrets; near {rows |> List.filter _.Near |> List.length}"
