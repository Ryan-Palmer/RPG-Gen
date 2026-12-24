// Who of a story's people ever speaks, how long after they come in, and what is read before their first line (#445).
// No model. Build first.
//   dotnet fsi count.fsx labelled <runs folder> <run>=<answers folder>,...    speakers by the blind readers of #379 (key.jsonl and a reader)
//       then the six pages of the marks go to pages.jsonl beside this file, if it is not there (voice-ahead.md, section 5)
//   dotnet fsi count.fsx play <runs folder> <run name part>,...               ordinary play: who is spoken to, as nobody has labelled it
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.tail |> Array.toList

let read<'line> path = Jsonl.read<'line> path |> Result.defaultWith (fun error -> failwith $"{path}: {error}")

type Key = { Id: string; Arm: string; Source: string }
type Answer = { Id: string; Speakers: string list }

/// The people outside the party after each page who could have a voice: here, able to talk, with a look.
let voiced (pages: Page list) =
    [ for count in 1 .. pages.Length ->
          let soFar = List.truncate count pages
          let world = Evolve.ofPages soFar

          Speakers.people soFar
          |> List.filter (fun person -> not (List.contains person.Id world.Party) && (Clips.description None person).IsSome) ]

/// Page index each clip's person is first here with a look.
let arrivals (pages: Page list) =
    voiced pages
    |> List.indexed
    |> List.collect (fun (index, people) -> people |> List.map (fun person -> Clips.path person, index))
    |> List.groupBy fst
    |> List.map (fun (path, seen) -> path, seen |> List.map snd |> List.min)
    |> Map.ofList

let median (values: float list) = if values.IsEmpty then nan else (List.sort values)[values.Length / 2]
let spread name (values: float list) =
    let sorted = List.sort values
    if sorted.IsEmpty then printfn $"{name}: none"
    else printfn "%s: n %d, least %.1f, quarter %.1f, median %.1f, three quarters %.1f, most %.1f" name sorted.Length sorted.Head sorted[sorted.Length / 4] (median sorted) sorted[3 * sorted.Length / 4] (List.last sorted)

/// Seconds of sound, at 11.2 characters a second (#46: 409 characters in 36.4 s). Too slow: the marks' six pages were read
/// at 14.8 (voice-ahead.md, section 6). Kept, as the marks were set with it.
let sound (text: string) = float text.Length / 11.2

/// Of a first line: pages since the person was first here (0: the same page), and the sound before the line.
type First = { Story: string; Page: int; Since: int; Lead: float; Whole: float; Told: string; Quote: string; Person: Character option }

/// A page for the marks, up to the end of a person's first line.
type Picked = { Source: string; Lead: float; Before: string; Line: string; Person: Character }

let report (made: int) (stories: int) (pages: int) (firsts: First list) =
    printfn "stories %d, turn pages %d, people who could have a voice %d, of whom speak %d; pages with a first line %d" stories pages made firsts.Length (firsts |> List.distinctBy (fun one -> one.Story, one.Page) |> List.length)
    printfn "first line on the page they come in on: %d; one page later: %d; two or more: %d" (firsts |> List.filter (fun one -> one.Since = 0) |> List.length) (firsts |> List.filter (fun one -> one.Since = 1) |> List.length) (firsts |> List.filter (fun one -> one.Since > 1) |> List.length)
    spread "seconds of sound before the first line" (firsts |> List.map _.Lead)
    spread "seconds of sound in the page" (firsts |> List.map _.Whole)
    for least in [ 1.0; 7.0; 10.0; 20.0; 45.0 ] do
        printfn "  lead under %.0f s: %d" least (firsts |> List.filter (fun one -> one.Lead < least) |> List.length)
    // Made at the line, the voice takes 7.2 s, and each second of the narrator's sound before it is made in 0.84 s (#46, play mode).
    spread "seconds of silence before the line, made at the line" (firsts |> List.map (fun one -> max 0.0 (7.2 - 0.16 * one.Lead)))
    for least in [ 0.0; 1.0; 2.0; 3.0 ] do
        printfn "  over %.0f s: %d" least (firsts |> List.filter (fun one -> 7.2 - 0.16 * one.Lead > least) |> List.length)
    // The same by the marks' run: 14.8 characters and 0.125 s saved up a second, a voice in 8.1 s and in 6.8 s at best.
    for made in [ 8.1; 6.8 ] do
        let silences = firsts |> List.map (fun one -> max 0.0 (made - 0.125 * float one.Told.Length / 14.8))
        spread $"as measured, a voice in {made} s: seconds of silence before the line" silences
        printfn "  none: %d, over 5 s: %d" (silences |> List.filter ((=) 0.0) |> List.length) (silences |> List.filter (fun silence -> silence > 5.0) |> List.length)

    printfn "  first page of the story (opening): %d" (firsts |> List.filter (fun one -> one.Page = 0) |> List.length)

match args with
| [ "labelled"; runs; pairs ] ->
    let all =
        [ for pair in pairs.Split ',' do
              let run, answers = let parts = pair.Split '=' in parts[0], parts[1]
              let keys = read<Key> (Path.Combine(answers, "key.jsonl")) |> List.filter (fun key -> key.Arm = "new")
              let reader = Directory.GetFiles(answers, "reader-*.jsonl") |> Array.sort |> Array.head |> read<Answer> |> List.map (fun answer -> answer.Id, answer.Speakers) |> Map.ofList
              for scenario, seed, pages in Images.readSet (Path.Combine(runs, run, "pages.jsonl")) |> Result.defaultWith failwith do
                  let here = arrivals pages
                  let people = voiced pages
                  let firsts =
                      [ for index, page in List.indexed pages do
                            match keys |> List.tryFind (fun key -> key.Source = $"{scenario} seed {seed} p{page.Number}") with
                            | None -> ()
                            | Some key ->
                                let quotes = Speakers.quotations page.Narration
                                for quote, name in List.zip quotes reader[key.Id] do
                                    match people[index] |> List.tryFind (fun person -> String.Equals(person.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)) with
                                    | Some person when Speakers.quotes page.Narration |> List.contains quote ->
                                        Clips.path person,
                                        { Story = $"{run}/{scenario} {seed}"; Page = index; Since = index - here[Clips.path person]; Lead = sound (page.Narration.Substring(0, quote.Start)); Whole = sound page.Narration; Told = page.Narration.Substring(0, quote.Start); Quote = Speakers.text page.Narration quote; Person = Some person }
                                    | _ -> () ]
                      |> List.distinctBy fst
                      |> List.map snd
                  // How many pages each person speaks on, from the page they first do (#445, section 7).
                  let speaking =
                      [ for index, page in List.indexed pages do
                            match keys |> List.tryFind (fun key -> key.Source = $"{scenario} seed {seed} p{page.Number}") with
                            | None -> ()
                            | Some key ->
                                let quotes = Speakers.quotations page.Narration
                                for quote, name in List.zip quotes reader[key.Id] do
                                    match people[index] |> List.tryFind (fun person -> String.Equals(person.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)) with
                                    | Some person when Speakers.quotes page.Narration |> List.contains quote -> person, index
                                    | _ -> () ]
                      |> List.distinctBy (fun (person, index) -> Clips.path person, index)

                  for _, lines in speaking |> List.groupBy (fst >> Clips.path) do
                      printfn "SPEAKS %d pages, of %d the story had left; child %b" lines.Length (pages.Length - snd lines.Head) (Portraits.isChild (fst lines.Head))

                  // Voices made after each page, one at a time (section 8): who still has none at their first line, for a
                  // player who sends the next line `typing` seconds after the page's sound is over. A voice cut short is
                  // begun again.
                  // Twice: by section 6's times, and by those of section 10's run (mark 7), which saved up nothing.
                  for times, saved, voice in [ "section 6", 0.11, 8.1; "section 10", 0.0, 11.5; "section 12", 0.037, 8.7 ] do
                   for typing in [ 0.0; 2.0; 5.0; 10.0; 20.0; 30.0 ] do
                      let made =
                          List.zip pages people
                          |> List.scan (fun (made: Set<string>) (page, here) ->
                              let quiet = saved * float page.Narration.Length / 14.8 + typing - 4.0

                              here
                              |> List.distinctBy Clips.path
                              |> List.filter (fun person -> not (made.Contains(Clips.path person)))
                              |> List.fold (fun (made: Set<string>, left) person ->
                                  let needs = if Portraits.isChild person then 3.0 * voice else voice
                                  if left >= needs then made.Add(Clips.path person), left - needs else made, 0.0) (made, quiet)
                              |> fst) Set.empty

                      let lines = speaking |> List.groupBy (fst >> Clips.path) |> List.map (fun (path, lines) -> path, snd lines.Head)
                      printfn "WAITS %s: %.0f %d %d" times typing (lines |> List.filter (fun (path, index) -> not (made[index].Contains path)) |> List.length) lines.Length

                  yield here.Count, pages.Length - 1, firsts ]
    report (all |> List.sumBy (fun (made, _, _) -> made)) all.Length (all |> List.sumBy (fun (_, pages, _) -> pages)) (all |> List.collect (fun (_, _, firsts) -> firsts))

    let file = Path.Combine(__SOURCE_DIRECTORY__, "pages.jsonl")

    if not (File.Exists file) then
        let grown =
            all
            |> List.collect (fun (_, _, firsts) -> firsts)
            |> List.filter (fun one -> not (Portraits.isChild one.Person.Value))
            |> List.sortBy (fun one -> one.Lead, one.Story)

        [ 0; 1; grown.Length / 4; grown.Length / 2; 3 * grown.Length / 4; grown.Length - 1 ]
        |> List.map (fun index ->
            let one = grown[index]
            { Source = $"{one.Story} p{one.Page}"; Lead = Math.Round(one.Lead, 1); Before = one.Told; Line = one.Quote; Person = one.Person.Value })
        |> List.map Json.serialize
        |> fun lines -> File.WriteAllLines(file, lines)
| [ "play"; runs; parts ] ->
    let talk = Regex(@"[""“”]|\b(asks?|tells?|says?|shouts?|talks?|calls?|demands?|questions?|warns?|greets?|thanks?|promises?|offers?|whispers?|begs?|pleads?|persuades?)\b", RegexOptions.IgnoreCase)
    for part in parts.Split ',' do
        for folder in Directory.GetDirectories(runs, $"*{part}") |> Array.sort do
            let all =
                [ for scenario, seed, pages in Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.defaultWith failwith do
                      let here = arrivals pages
                      let people = voiced pages
                      let firsts =
                          [ for index, page in List.indexed pages do
                                if index > 0 && page.Round.IsNone && talk.IsMatch page.Input then
                                    // Spoken to: named, or the only one here before the page.
                                    let before = people[index - 1]
                                    let named = before |> List.filter (fun person -> Cues.namesSomeone person.Name (Id.character person.Id) page.Input)
                                    let to' = if named.IsEmpty && before.Length = 1 then before else named
                                    for person in to' do
                                        Clips.path person, { Story = $"{scenario} {seed}"; Page = index; Since = index - here[Clips.path person]; Lead = nan; Whole = sound page.Narration; Told = ""; Quote = ""; Person = Some person } ]
                          |> List.distinctBy fst
                          |> List.map snd
                      yield here.Count, pages.Length - 1, firsts ]
            let firsts = all |> List.collect (fun (_, _, firsts) -> firsts)
            printfn "%s: stories %d, pages %d, people %d, spoken to %d; at once %d, a page later %d, later %d" (Path.GetFileName folder) all.Length (all |> List.sumBy (fun (_, pages, _) -> pages)) (all |> List.sumBy (fun (made, _, _) -> made)) firsts.Length (firsts |> List.filter (fun one -> one.Since = 0) |> List.length) (firsts |> List.filter (fun one -> one.Since = 1) |> List.length) (firsts |> List.filter (fun one -> one.Since > 1) |> List.length)
| _ -> printfn "see the top of this file"

// ---------- What a voice made ahead could get wrong ----------

match args with
| mode :: runs :: names :: _ ->
    let folders =
        names.Split ','
        |> Array.collect (fun name ->
            if mode = "labelled" then [| Path.Combine(runs, name.Split('=')[0]) |] else Directory.GetDirectories(runs, $"*{name}"))
    let changes =
        [ for folder in folders do
              for scenario, seed, pages in Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.defaultWith failwith do
                  let people = voiced pages
                  let descriptions = people |> List.collect (List.map (fun person -> Clips.path person, (Clips.description None person).Value))
                  for path, seen in descriptions |> List.groupBy fst do
                      yield $"{scenario} {seed} {path}", seen |> List.map snd |> List.distinct, people |> List.collect id |> List.exists (fun person -> Clips.path person = path && person.Pronouns.IsNone) ]
    let newOnAPage =
        [ for folder in folders do
              for _, _, pages in Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.defaultWith failwith do
                  yield! arrivals pages |> Map.toList |> List.countBy snd |> List.map snd ]
    let quotedArrivals =
        [ for folder in folders do
              for scenario, seed, pages in Images.readSet (Path.Combine(folder, "pages.jsonl")) |> Result.defaultWith failwith do
                  for index in arrivals pages |> Map.values |> Seq.distinct |> Seq.filter (fun index -> index > 0) do
                      yield not (Speakers.quotes pages[index].Narration).IsEmpty ]
    printfn "people %d, whose look or pronouns changed while they were here %d, without pronouns %d, children %d" changes.Length (changes |> List.filter (fun (_, looks, _) -> looks.Length > 1) |> List.length) (changes |> List.filter (fun (_, _, none) -> none) |> List.length) (changes |> List.filter (fun (_, looks, _) -> Regex.IsMatch(looks.Head, @"^A (boy|girl|child)\b")) |> List.length)
    printfn "new people on one page: %A" (newOnAPage |> List.countBy id |> List.sort)
    printfn "turn pages somebody comes in on %d, with a quote %d" quotedArrivals.Length (quotedArrivals |> List.filter id |> List.length)
    for name, looks, _ in changes |> List.filter (fun (_, looks, _) -> looks.Length > 1) |> List.truncate 6 do
        printfn "  %s: %s" name (String.concat " => " looks)
| _ -> ()
