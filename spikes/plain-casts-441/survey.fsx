// #441: every plain cast in the saved pages ("casts <a spell the member knows>") and the step that lost it. No model.
//   dotnet fsi spikes/plain-casts-441/survey.fsx <folder> <rows.tsv> [--words]
// --words adds the player's words and the act's intent to the rows: only for eval runs, never for a player's own stories.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let root = fsi.CommandLineArgs[1]
let withWords = fsi.CommandLineArgs |> Array.contains "--words"
let casting = Regex(@"\bcast(?:s|ing)?\b", RegexOptions.IgnoreCase)

/// The saved pages of one file, by story.
let storiesOf (file: string) =
    let lines = File.ReadAllLines file

    if not (lines |> Array.exists casting.IsMatch) then
        []
    else
        [ for line in lines do
              if line.StartsWith "{" then
                  use doc = JsonDocument.Parse line

                  let inner =
                      match doc.RootElement.TryGetProperty "Page" with
                      | true, page -> page
                      | _ -> doc.RootElement

                  let text (name: string) =
                      match doc.RootElement.TryGetProperty name with
                      | true, value -> value.ToString()
                      | _ -> ""

                  match Json.deserialize<Page> (inner.GetRawText()) with
                  | Ok page -> (text "Scenario", text "Seed"), page
                  | Error _ -> () ]
        |> List.groupBy fst
        |> List.map (snd >> List.map snd)

let kindOf (kind: ActionKind) =
    match kind with
    | Cast _ -> "Cast"
    | Attack _ -> "Attack"
    | UseFeature _ -> "Feature"
    | Impossible _ -> "Impossible"
    | NoRoll _ -> "NoRoll"
    | Check(_, SkillCheck skill, _, _, _) -> $"Check {skill}"
    | Check _ -> "Check other"
    | _ -> "Other"

/// Who casts it: the member who knows it, named last before "cast" in the sentence; otherwise its only knower.
let casterOf (world: World) (sentence: string) (spell: string) =
    let knowers =
        world.Party
        |> List.choose world.Characters.TryFind
        |> List.filter (fun member' -> member'.Spells |> Option.exists (Set.contains spell))

    let before = sentence.Substring(0, casting.Match(sentence).Index)

    world.Party
    |> List.choose world.Characters.TryFind
    |> List.map (fun member' -> member', before.LastIndexOf(member'.Name.Split(' ')[0], StringComparison.OrdinalIgnoreCase))
    |> List.filter (fun (_, at) -> at >= 0)
    |> List.sortByDescending snd
    |> List.tryHead
    |> Option.map fst
    |> function
        | Some named -> knowers |> List.tryFind (fun knower -> knower.Id = named.Id)
        | None -> List.tryExactlyOne knowers

let clean (text: string) = Regex.Replace(text, @"\s+", " ")

let rowsOf (file: string) (pages: Page list) =
    [ for index, page in List.indexed pages do
          if index > 0 && casting.IsMatch page.Input then
              let world = Evolve.ofPages (List.truncate index pages)

              for sentence in Regex.Split(Cues.outsideQuotes page.Input, @"(?<=[.!?;])\s+") |> Array.filter casting.IsMatch do
                  let after = sentence.Substring(casting.Match(sentence).Index)

                  for spell in Spellcasting.namedSpells after do
                      match casterOf world sentence spell with
                      | None -> ()
                      | Some caster ->
                          let own (actions: PlannedAction list) = actions |> List.filter (fun action -> action.Actor = caster.Id)

                          let castsIt (action: PlannedAction) =
                              match action.Kind with
                              | Cast(SpellId key, _) -> key = spell
                              | _ -> false

                          let raw = page.Interpreted |> Option.map (_.Answer >> own)
                          let final = own page.Actions

                          let refusal =
                              page.Rolls
                              |> List.tryPick (function
                                  | Refused(who, reason) when who = caster.Id -> Some reason
                                  | _ -> None)

                          let first = (raw |> Option.defaultValue final) |> List.tryFind castsIt |> Option.orElse (List.tryHead (raw |> Option.defaultValue final))
                          let intent = first |> Option.map _.Intent |> Option.defaultValue ""

                          let step =
                              match raw with
                              | _ when final |> List.exists castsIt && refusal.IsSome -> "cast, refused by Core"
                              | Some raw when final |> List.exists castsIt && not (raw |> List.exists castsIt) -> "cast, saved by code"
                              | _ when final |> List.exists castsIt -> "cast"
                              | Some raw when raw |> List.exists castsIt -> "lost by code"
                              | Some raw when raw.IsEmpty -> "lost: model gave no act"
                              | Some _ -> "lost: model's kind"
                              | None -> "lost, no trace"

                          let effect =
                              if world.Party |> List.exists (fun id -> not (Sheet.canAct world.Characters[id]) && id = caster.Id) then "cannot act" else ""

                          String.concat "\t"
                              [ Path.GetRelativePath(root, file).Replace('\\', '/')
                                string page.Number
                                (if world.Combat.IsSome then "fight" else "outside")
                                spell
                                step
                                (raw |> Option.map (List.map (_.Kind >> kindOf) >> String.concat "+") |> Option.defaultValue "-")
                                (final |> List.map (_.Kind >> kindOf) |> String.concat "+")
                                (if casting.IsMatch intent then "says cast" elif (Spellcasting.namedSpells intent).Contains spell then "names spell" else "neither")
                                (if refusal.IsSome then "refused" else "")
                                effect
                                (if withWords then clean page.Input else "")
                                (if withWords then clean intent else "")
                                (if withWords then refusal |> Option.map clean |> Option.defaultValue "" else "") ] ]

let files = Directory.GetFiles(root, "pages.jsonl", SearchOption.AllDirectories)

let rows =
    files
    |> Array.Parallel.map (fun file ->
        try
            storiesOf file |> List.collect (rowsOf file)
        with error ->
            eprintfn "%s: %s" file (error.Message.Split('\n')[0])
            [])
    |> List.concat

File.WriteAllLines(fsi.CommandLineArgs[2], rows)
printfn "%d files, %d plain casts" files.Length rows.Length
