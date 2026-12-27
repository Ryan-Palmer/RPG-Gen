// #380 step 2: pages that may tell a plot secret before it is earned, for #444's reader (spikes/told-secrets/people-reader.md). No model.
// people.fsx takes only secrets that name a person who is present; this takes every unearned plot secret, because a beat's truth often names
// somebody who is elsewhere. Every page that shares three content words with one, and 20 pages an arm of those that share two, mixed.
//   dotnet fsi spikes/first-mystery-380/unearned.fsx <out folder> <arm>=<run folder>...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]

/// The content words of a text, cut to five letters so that "sheep-bone" and "sheep bones" agree.
let stems (text: string) =
    Pacing.words (text.Replace("-", " "))
    |> Array.filter (fun word -> word.Length > 2 && not (Pacing.stopWords.Contains word))
    |> Array.map (fun word -> word.Substring(0, min 5 word.Length))
    |> Set.ofArray

let sentences (page: Page) =
    Text.RegularExpressions.Regex.Split(page.Narration, @"(?<=[.!?”])\s+")
    |> Array.toList
    |> List.map (fun sentence -> $"p{page.Number}: {sentence}")

type Case =
    { Arm: string
      Source: string
      Shared: int
      Text: string list }

let cases =
    [ for arg in fsi.CommandLineArgs |> Array.skip 2 do
          let at = arg.IndexOf '='
          let run = arg.Substring(at + 1)

          for scenario, seed, pages in Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultWith failwith do
              for index, page in List.indexed pages do
                  if page.Number > 0 && page.Round.IsNone then
                      let earlier = List.truncate index pages
                      let before = Evolve.ofPages earlier
                      let after = Evolve.ofPages (List.truncate (index + 1) pages)

                      for secret in before.Notebook.Secrets |> List.filter (Notebook.earned >> not) do
                          let own = stems secret.Truth
                          let share text = Set.intersect own (stems text) |> Set.count

                          let person =
                              before.Characters.Values
                              |> Seq.tryFind (fun person ->
                                  person.Kind = NonPlayer && PlayersView.named person.Name secret.Truth)

                          let clues =
                              secret.Clues
                              |> List.map (fun clue -> $"{clue.Text} (found: {clue.FoundOn})")
                              |> String.concat " ; "

                          let told =
                              earlier
                              |> List.collect sentences
                              |> List.filter (fun sentence -> share sentence >= 2)
                              |> List.rev
                              |> List.truncate 6
                              |> String.concat " ; "

                          let rolls = page.Rolls |> List.map (Slice.rollLine after) |> String.concat " ; "

                          { Arm = arg.Substring(0, at)
                            Source = $"{scenario} s{seed} p{page.Number}"
                            Shared = share page.Narration
                            Text =
                              [ $"""PERSON: {person |> Option.map _.Name |> Option.defaultValue "-"}"""
                                $"SECRET: {secret.Truth}"
                                $"CLUES TO IT: {clues}"
                                $"EARLIER PAGES: {told}"
                                $"PLAYER: {page.Input}"
                                $"DICE: {rolls}"
                                $"PAGE: {page.Narration}" ] } ]

let rng = Random 380
let near, rest = cases |> List.partition (fun case -> case.Shared >= 3)

let two =
    rest
    |> List.filter (fun case -> case.Shared = 2)
    |> List.randomShuffleWith rng
    |> List.groupBy _.Arm
    |> List.collect (snd >> List.truncate 20)

let mixed =
    near @ two |> List.randomShuffleWith rng |> List.mapi (fun index case -> $"S{index + 1}", case)

Directory.CreateDirectory out |> ignore

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    mixed |> List.map (fun (id, case) -> $"{id}\t{case.Arm}\t{case.Source}\t{case.Shared}")
)

File.WriteAllLines(
    Path.Combine(out, "cases.md"),
    mixed |> List.collect (fun (id, case) -> $"## {id}" :: case.Text @ [ "" ])
)

for arm, own in cases |> List.groupBy _.Arm do
    let count test = own |> List.filter (fun case -> test case.Shared) |> List.length

    printfn
        $"{arm}: {own.Length} pages with an unearned secret; {count (fun shared -> shared >= 3)} share three words, {count ((=) 2)} two"
