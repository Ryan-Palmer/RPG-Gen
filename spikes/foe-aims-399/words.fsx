// #399 section 5, tried on saved round pages, no model and no story text: how many words of the beat code's shorter
/// sentences save, and what a word of the beat costs on the page. dotnet fsi spikes/foe-aims-399/words.fsx <runs folder>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let words (text: string) = (Pacing.words text).Length

type Row =
    { Key: string
      Heroes: int
      First: bool
      Beat: int
      Page: int
      /// Words of the sentences that tell each missing foe's turn, and of code's one sentence for them all.
      Missers: int
      Misses: (int * int) option
      /// The words that tell the blow of the foe who would speak, and code's short sentence for it.
      Own: (int * int) option }

let sentences (beat: string) = Text.RegularExpressions.Regex.Split(beat, @"(?<=[.!?][”""']?)\s+") |> Array.toList

/// The sentences whose first-named person is this one.
let toldOf (names: Map<CharacterId, string>) (who: CharacterId) (beat: string) =
    sentences beat
    |> List.filter (fun sentence ->
        names
        |> Map.toList
        |> List.choose (fun (id, name) ->
            match sentence.IndexOf(name, StringComparison.OrdinalIgnoreCase) with
            | -1 -> None
            | at -> Some((at, -name.Length), id))
        |> List.sort
        |> List.tryHead
        |> Option.exists (snd >> (=) who))

let rowsOf (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for before, after, page in List.zip3 (List.truncate pages.Length worlds) (List.tail worlds) pages do
          if page.Round.IsSome && page.Number > 0 && page.Beat <> "" then
              let names = after.Characters |> Map.filter (fun _ one -> one.Location = after.PartyLocation || one.Location = before.PartyLocation) |> Map.map (fun _ one -> one.Name)
              let isFoe id = not (List.contains id after.Party)
              let blows = page.Rolls |> List.choose (function Attacked(attacker = who; target = target; hit = hit) when isFoe who -> Some(who, target, hit) | _ -> None)
              let told who = toldOf names who page.Beat |> List.sumBy words
              let missers = blows |> List.groupBy (fun (who, _, _) -> who) |> List.filter (fun (_, blows) -> blows |> List.forall (fun (_, _, hit) -> not hit)) |> List.map fst
              let the who = names.TryFind who |> Option.defaultValue "?"

              let misses =
                  let own = missers |> List.map told

                  if missers.Length >= 2 && own |> List.forall ((<) 0) then
                      Some(List.sum own, words $"{missers |> List.map the |> Names.joinAnd} hit nobody.")
                  else
                      None

              let own =
                  blows
                  |> List.tryFind (fun (who, _, _) -> after.Characters[who].StatBlock |> Option.bind Srd.tryStatBlock |> Option.exists _.Talks)
                  |> Option.bind (fun (who, target, hit) ->
                      let line = if hit then $"{the who} strikes {the target}." else $"{the who} misses {the target}."
                      match told who with
                      | 0 -> None
                      | said -> Some(said, words line))

              { Key = page.Input + string (page.Narration.GetHashCode())
                Heroes = before.Party.Length
                First = page.Round = Some 1
                Beat = words page.Beat
                Page = words page.Narration
                Missers = missers.Length
                Misses = misses
                Own = own } ]

let rows =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
    |> List.filter File.Exists
    |> List.collect (fun file -> match (try Images.readSet file with _ -> Error "unreadable") with Ok stories -> stories |> List.collect (fun (_, _, pages) -> rowsOf pages) | Error _ -> [])
    |> List.distinctBy _.Key

let average (numbers: int list) = if numbers.IsEmpty then nan else numbers |> List.averageBy float

for name, fits in [ "two heroes", (fun row -> row.Heroes = 2); "four heroes", (fun row -> row.Heroes = 4) ] do
    let own = rows |> List.filter fits
    let beats, pages = own |> List.map (_.Beat >> float), own |> List.map (_.Page >> float)
    let meanBeat, meanPage = List.average beats, List.average pages
    let slope = (List.map2 (fun beat page -> (beat - meanBeat) * (page - meanPage)) beats pages |> List.sum) / (beats |> List.sumBy (fun beat -> (beat - meanBeat) ** 2.0))
    printfn $"\n{name}: {own.Length} round pages, beat {meanBeat:F0} words, page {meanPage:F0}; one word more in the beat goes with {slope:F2} more on the page"
    let merged = own |> List.choose _.Misses
    printfn $"  two foes or more who hit nobody: {own |> List.filter (fun row -> row.Missers >= 2) |> List.length} pages, {merged.Length} readable: {average (List.map fst merged):F1} words now, {average (List.map snd merged):F1} in one sentence"
    let speaker = own |> List.filter _.First |> List.choose _.Own
    printfn $"  first rounds with a talking foe's blow: {speaker.Length} readable: {average (List.map fst speaker):F1} words now, {average (List.map snd speaker):F1} in the short sentence"
