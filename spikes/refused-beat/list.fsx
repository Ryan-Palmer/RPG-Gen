// Every fresh page with a refused act of a hero who could act, with what its writers had. No model.
// Fresh: its text is in no earlier file. out.jsonl holds story text: never commit it.
//   dotnet fsi spikes/refused-beat/list.fsx <out.jsonl> <since, as 20261229> <folder> ...
#load "../refs.fsx"
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let out, since, folders = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], List.ofArray fsi.CommandLineArgs[3..]
let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let pageOf (line: string) =
    try
        use doc = JsonDocument.Parse line
        let whole = doc.RootElement
        let page = match whole.TryGetProperty "Page" with | true, page -> page | _ -> whole
        let text (name: string) = match whole.TryGetProperty name with | true, value -> value.ToString() | _ -> ""
        match Json.deserialize<Page>(page.GetRawText()) with
        | Ok page -> Some((text "Scenario", text "Seed"), page)
        | Error _ -> None
    with _ -> None

let files =
    [ for folder in folders do
          for file in Directory.EnumerateFiles(folder, "pages.jsonl", SearchOption.AllDirectories) do
              let run = Regex.Match(file.Replace('\\', '/'), @"/(202\d{5}-[^/]+)/").Groups[1].Value
              if String.CompareOrdinal(run, since) >= 0 then run, file ]
    |> List.sortBy fst

/// blow, spell, or another act; a blow or spell that the Interpreter wrote as impossible goes by its words.
let kindOf (action: PlannedAction) =
    match action.Kind with
    | Attack _ -> "blow"
    | Cast _ -> "spell"
    | _ when not (Spellcasting.namedSpells action.Intent).IsEmpty || Regex.IsMatch(action.Intent, @"\bcasts?\b|\bspell\b", RegexOptions.IgnoreCase) -> "spell"
    | _ when Regex.IsMatch(action.Intent, @"\b(attacks?|strikes?|shoots?|swings?|stabs?|slash(es)?|hits?|fires?|kicks?|punch(es)?|lunges?|cuts?)\b", RegexOptions.IgnoreCase) -> "blow"
    | _ -> "other"

let rows =
    [ for run, file in files do
          let stories =
              File.ReadLines file |> Seq.choose pageOf |> List.ofSeq |> List.groupBy fst |> List.map (snd >> List.map snd)
          for pages in stories do
              let mutable world, before = Evolve.ofPages [], ""
              for page in pages do
                  let refused =
                      if page.Input = "" then [] else
                      page.Rolls
                      |> List.choose (function
                          | Refused(who, reason) when List.contains who world.Party && world.Characters.TryFind who |> Option.exists Sheet.canAct -> Some(who, reason)
                          | _ -> None)
                      |> List.distinct
                  yield
                      {| Run = run; Page = page.Number; Round = page.Round.IsSome; Input = clean page.Input; Beat = clean page.Beat
                         Narration = page.Narration; Before = before
                         Hurt = page.Events |> List.exists (fun event -> event.IsDamaged || event.IsLifeChanged)
                         Settled = (if page.Round.IsSome then [] else SettledPrompts.noBlow world page.Events (page.Actions |> List.map (fun action -> action, page.Rolls |> List.filter (function Refused(who, _) -> who = action.Actor | roll -> roll.IsAttacked))))
                         Refused =
                          [ for who, reason in refused do
                                let acts = page.Actions |> List.filter (fun action -> action.Actor = who)
                                let act = acts |> List.tryFind (fun action -> action.Kind = Impossible reason) |> Option.orElse (List.tryLast acts)
                                {| Hero = Slice.name world who; Act = act |> Option.map (_.Intent >> clean) |> Option.defaultValue ""; Reason = clean reason; Kind = act |> Option.map kindOf |> Option.defaultValue "other" |} ]
                         Acts = [ for action in page.Actions -> $"{Slice.name world action.Actor}: {clean action.Intent}" ] |}
                  world <- Evolve.fold world (Evolve.pageEvents page)
                  before <- page.Narration ]
    |> List.distinctBy _.Narration

File.WriteAllLines(out, rows |> List.filter (fun row -> not row.Refused.IsEmpty) |> List.map (fun row -> JsonSerializer.Serialize row))
for round in [ false; true ] do
    let here = rows |> List.filter (fun row -> row.Round = round)
    let some = here |> List.filter (fun row -> not row.Refused.IsEmpty)
    printfn "fight %b: %d pages, %d with a refusal, %d refused acts %A" round here.Length some.Length (some |> List.sumBy _.Refused.Length) (some |> List.collect _.Refused |> List.countBy _.Kind)
