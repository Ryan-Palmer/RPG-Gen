// #356, offline and read-only, a count for reading by hand: pages whose narration gives a personal name nobody in the
// world has, while the page made, or has with the party, somebody whose own name is only a kind or a role ("Hooded Figure",
// "Dockworker"). A name counts when the words tie it to a person: it speaks, is called so, or stands beside that role.
// Usage: dotnet fsi renamed.fsx [<first run stamp>]   (build first)
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"
let since = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "2026"

let verbs =
    "says|said|asks|asked|whispers|whispered|mutters|muttered|replies|replied|gasps|gasped|looks|looked|nods|nodded|shouts|shouted|murmured|rasped|cried|turned|stammered|hissed|growled|croaked|stepped|stared"

let tied (name: string) (text: string) =
    Regex.IsMatch(text, $@"\b{name}\b,? (?:{verbs})\b")
    || Regex.IsMatch(text, $@"\b(?:named|called|name is|name was|I am|I'm) {name}\b")

/// Capitalised words tied to a person, at a sentence's start too, that no page anywhere writes in small letters.
let tiedNames (ordinary: Set<string>) (known: string) (text: string) =
    let known = Regex.Matches(known.ToLowerInvariant(), @"\p{L}+") |> Seq.map _.Value |> Set.ofSeq

    Regex.Matches(text, @"\b[A-Z][a-z]{2,}\b")
    |> Seq.map _.Value
    |> Seq.distinct
    |> Seq.filter (fun word ->
        let small = word.ToLowerInvariant()
        not (known.Contains small || ordinary.Contains small) && tied word text)
    |> Seq.toList

/// Every word some saved page's narration writes in small letters.
let ordinary =
    Directory.GetDirectories runs
    |> Seq.map (fun folder -> Path.Combine(folder, "pages.jsonl"))
    |> Seq.filter File.Exists
    |> Seq.collect File.ReadLines
    |> Seq.choose (fun line -> Json.deserialize<Scorecard.SavedPage> line |> Result.toOption)
    |> Seq.collect (fun saved -> Regex.Matches(saved.Page.Narration, @"(?<![\p{L}'’])[a-z]{3,}\b") |> Seq.map _.Value)
    |> Set.ofSeq

let mutable pagesRead = 0

let found =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if run >= since && File.Exists file then
              let saved =
                  File.ReadLines file
                  |> Seq.filter (fun line -> line.Trim() <> "")
                  |> Seq.map Json.deserialize<Scorecard.SavedPage>
                  |> Seq.choose Result.toOption
                  |> Seq.toList

              for (scenario, seed), story in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  let pages = story |> List.map _.Page |> List.sortBy _.Number

                  let step (world: World) (page: Page) =
                      let after = Evolve.fold world (Evolve.pageEvents page)
                      pagesRead <- pagesRead + 1

                      // Names of the people, places and things in the world and its setting; not its facts, quests or the arc: a
                      // name only those know belongs to nobody the world has.
                      let everything =
                          [ yield! after.Characters.Values |> Seq.map _.Name
                            yield! after.Locations.Values |> Seq.map _.Name
                            yield! after.Items.Values |> Seq.map _.Name
                            Json.serialize after.Bible
                            yield! pages |> Seq.map _.Input ]
                          |> String.concat " "

                      let names =
                          tiedNames ordinary everything page.Narration

                      let unnamed =
                          World.present after
                          |> List.filter (fun person -> person.Kind = NonPlayer && not (Names.isNamedPerson person.Name))

                      let row =
                          if page.Number > 0 && not names.IsEmpty then
                              Some(run, $"{scenario}-s{seed}", page, names, unnamed |> List.map _.Name, World.present after |> List.filter (fun person -> person.Kind = NonPlayer) |> List.map _.Name)
                          else
                              None

                      row, after

                  yield! (try pages |> List.mapFold step (Evolve.ofPages []) |> fst |> List.choose id with _ -> []) ]

for run, story, page, names, _, present in found do
    let around (name: string) =
        let at = page.Narration.IndexOf name
        page.Narration.Substring(max 0 (at - 110), min 220 (page.Narration.Length - max 0 (at - 110))).Replace("\n", " ")

    printfn "%s %s p%d %A present %A\n   %s" run story page.Number names present (around names.Head)

printfn "pages %d; naming somebody the world lacks %d; of them with a nameless person there %d" pagesRead found.Length (found |> List.filter (fun (_, _, _, _, unnamed, _) -> not unnamed.IsEmpty) |> List.length)

// The other half: the words have a living person of the world act here, who is stored somewhere else, on a page that made
// somebody under another name (`made`) or made nobody.
let absent =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder |> string
          let file = Path.Combine(folder, "pages.jsonl")

          if run >= since && File.Exists file then
              let saved =
                  File.ReadLines file
                  |> Seq.filter (fun line -> line.Trim() <> "")
                  |> Seq.map Json.deserialize<Scorecard.SavedPage>
                  |> Seq.choose Result.toOption
                  |> Seq.toList

              for (scenario, seed), story in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  let step (world: World) (page: Page) =
                      let after = Evolve.fold world (Evolve.pageEvents page)
                      let near = Set.union (World.present world |> List.map _.Id |> Set.ofList) (World.present after |> List.map _.Id |> Set.ofList)
                      let nearWords = near |> Seq.collect (fun id -> Cues.namingWords after.Characters[id].Name) |> Set.ofSeq

                      let made =
                          page.Events
                          |> List.choose (function
                              | CharacterCreated person -> Some person.Name
                              | _ -> None)

                      let rows =
                          [ if page.Number > 0 then
                                for person in after.Characters.Values do
                                    if person.Kind = NonPlayer && person.Life = Alive && Names.isNamedPerson person.Name && not (near.Contains person.Id) then
                                        match Cues.namingWords person.Name |> List.tryFind (fun word -> not (nearWords.Contains word) && not (ordinary.Contains(word.ToLowerInvariant())) && tied word page.Narration) with
                                        | Some word -> run, $"{scenario}-s{seed}", page, person.Name, word, made
                                        | None -> () ]

                      rows, after

                  yield! (try story |> List.map _.Page |> List.sortBy _.Number |> List.mapFold step (Evolve.ofPages []) |> fst |> List.concat with _ -> []) ]

printfn "\nABSENT people the words have act here: %d; on a page that made somebody else %d" absent.Length (absent |> List.filter (fun (_, _, _, _, _, made) -> not made.IsEmpty) |> List.length)

for run, story, page, name, word, made in absent do
    let at = Regex.Match(page.Narration, $@"\b{word}\b").Index
    printfn "%s %s p%d '%s' made %A\n   %s" run story page.Number name made (page.Narration.Substring(max 0 (at - 110), min 240 (page.Narration.Length - max 0 (at - 110))).Replace("\n", " "))
