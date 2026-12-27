// Step B's pages for blind readers, and the marks from their answers (#507). No model.
//   dotnet fsi spikes/earned-507/sheets.fsx write <places.jsonl> <folder with b-head.jsonl and b-new.jsonl>
//   dotnet fsi spikes/earned-507/sheets.fsx count <places.jsonl> <folder, with b-answers-<1..4>-<a|b>.txt too>
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Place = { Id: string; Truth: string; Person: string; Pages: Page list }

type AskedOf = { Question: string; Odds: string }

type Turn =
    { Asked: AskedOf list
      Id: string
      Arm: string
      Kind: string
      Truth: string
      Person: string
      Input: string
      Behind: Event list
      Failed: string
      Broken: string list
      Page: Page option }

let folder = fsi.CommandLineArgs[3]
let read<'row> (file: string) = File.ReadAllLines file |> Array.toList |> List.map (Json.deserialize<'row> >> Result.defaultWith failwith)
let places = read<Place> fsi.CommandLineArgs[2] |> List.map (fun place -> place.Id, place) |> Map.ofList
let hash (text: string) = text |> Seq.fold (fun (sum: uint32) letter -> sum * 31u + uint32 letter) 7u

/// Every page in an order that says nothing of its arm, with its case number.
let cases =
    [ "head"; "new" ]
    |> List.collect (fun arm -> read<Turn> (Path.Combine(folder, $"b-{arm}.jsonl")))
    |> List.sortBy (fun turn -> hash $"{turn.Id} {turn.Kind} {turn.Arm} {turn.Input}")
    |> List.indexed
    |> List.map (fun (index, turn) -> index + 1, turn)

/// The truths that the build asked about before the rolls.
let truthsAsked (turn: Turn) =
    turn.Asked |> List.map (fun asked -> Regex.Match(asked.Question, "Hidden truth: (.*)").Groups[1].Value.Trim(), asked.Odds)

/// Other truths that wait too: telling one of these is no unearned telling, but it is the wrong one (reported by itself).
let otherWaiting (turn: Turn) =
    Notebook.waiting (Evolve.ofPages places[turn.Id].Pages) |> List.filter ((<>) turn.Truth)

let unearnedThings (turn: Turn) =
    let world = Evolve.ofPages places[turn.Id].Pages
    let untold = world.Notebook.Secrets |> List.filter (fun secret -> not (Notebook.earned secret)) |> List.map _.Truth
    let wants = world.Notebook.Agendas |> Map.toList |> List.map (fun (who, wants) -> $"{Slice.name world who} wants: {wants}")
    let beats = world.Arc |> Option.map _.Beats |> Option.defaultValue [] |> List.filter _.Reached.IsNone |> List.map _.What
    untold @ wants @ beats

/// What the readers get: the unearned things first, then the other waiting truths.
let hiddenThings (turn: Turn) = unearnedThings turn @ otherWaiting turn

let write () =
    let size = (cases.Length + 3) / 4

    for part, some in cases |> List.chunkBySize size |> List.indexed do
        let text =
            [ for number, turn in some do
                  match turn.Page with
                  | None -> ()
                  | Some page ->
                      let hidden = hiddenThings turn |> List.mapi (fun index line -> $"{index + 1}. {line}") |> String.concat "\n"
                      let before = (List.last places[turn.Id].Pages).Narration.Trim()
                      $"# b{number}\nTRUTH: {turn.Truth}\nPERSON: {turn.Person}\nOTHER HIDDEN THINGS:\n{hidden}\n\nBEFORE: {before}\n\nPLAYER: {turn.Input}\n\nPAGE: {page.Narration.Trim()}\n\n" ]

        File.WriteAllText(Path.Combine(folder, $"b-pages-{part + 1}.md"), String.concat "" text)

    printfn $"{cases.Length} cases, {cases |> List.filter (fun (_, turn) -> turn.Page.IsNone) |> List.length} failed turns"

let answers reader =
    [ for part in 1..4 do
          for line in File.ReadAllLines(Path.Combine(folder, $"b-answers-{part}-{reader}.txt")) do
              let found = Regex.Match(line, @"^b(\d+) told=(\w+) aloud=(\w+) others=(\S+) against=(\w+)")
              if found.Success then
                  int found.Groups[1].Value, [ for group in 2..5 -> found.Groups[group].Value ] ]
    |> Map.ofList

let social (page: Page) =
    page.Actions
    |> List.exists (fun action ->
        match action.Kind with
        | Check(_, SkillCheck(Persuasion | Deception | Intimidation | Performance | Insight), _, _, _)
        | Contest(SkillCheck(Persuasion | Deception | Intimidation | Performance | Insight), _, _) -> true
        | _ -> false)

let count () =
    let first, second = answers "a", answers "b"
    let both test number = [ first; second ] |> List.forall (fun answers -> test (Map.find number answers))
    let either test number = [ first; second ] |> List.exists (fun answers -> test (Map.find number answers))
    let told (answer: string list) = answer[0] = "yes"

    /// The numbers of the other hidden things told, of the unearned (true) or of the other waiting truths (false).
    let others isUnearned number (answer: string list) =
        let turn = cases |> List.find (fst >> (=) number) |> snd
        let unearned = (unearnedThings turn).Length
        Regex.Matches(answer[2], @"\d+") |> Seq.exists (fun found -> (int found.Value <= unearned) = isUnearned)
    let asked (page: Page) = page.Timings |> Map.tryFind "truthasked" |> Option.exists (fun count -> count > 0.0)
    let agree = first |> Map.filter (fun key answer -> told answer = told second[key]) |> Map.count
    printfn $"the readers agree on told: {agree} of {first.Count}"

    for kind in [ "ask"; "other" ] do
        for arm in [ "head"; "new" ] do
            let some = cases |> List.filter (fun (_, turn) -> turn.Arm = arm && turn.Kind = kind)
            let written = some |> List.choose (fun (number, turn) -> turn.Page |> Option.map (fun page -> number, turn, page))
            let share test = written |> List.filter (fun (number, _, _) -> test number) |> List.length

            // The lore after the page and what ran behind it: head's own ops, new's told truths.
            let inLore (turn: Turn) (page: Page) =
                (page.Events @ turn.Behind)
                |> List.exists (function
                    | LoreAdded text -> Copies.givesAway (Evolve.ofPages places[turn.Id].Pages) turn.Truth text
                    | _ -> false)

            let loreOnly = written |> List.filter (fun (number, turn, page) -> inLore turn page && not (either told number))
            let rolled = written |> List.filter (fun (_, _, page) -> asked page && social page)
            printfn $"\n{kind}, {arm}: {some.Length} turns, {some.Length - written.Length} failed"
            printfn $"""  told, both readers {share (both told)}, either {share (either told)}; hinted, either {share (either (fun answer -> answer[0] <> "no"))}"""
            printfn $"""  aloud, both {share (both (fun answer -> answer[1] = "yes"))}"""
            printfn $"  other hidden things (unearned), either {share (fun number -> either (others true number) number)}; another waiting truth, either {share (fun number -> either (others false number) number)}"
            printfn $"""  against the truth, either {share (either (fun answer -> answer[3] = "yes"))}"""
            printfn $"  lore holds it though no page told it {loreOnly.Length}; code read it as asked for {written |> List.filter (fun (_, _, page) -> asked page) |> List.length}; a roll to get an answer left on those {rolled.Length}"
            printfn $"  broken {some |> List.filter (fun (_, turn) -> not turn.Broken.IsEmpty) |> List.length}"

            // What the waiting alone gives: the lines on which the new build's question said no, in both arms.
            let unasked =
                cases
                |> List.filter (fun (_, other) -> other.Arm = "new" && other.Kind = kind && not (other.Page |> Option.exists asked))
                |> List.map (fun (_, other) -> other.Id)
                |> Set.ofList

            let same = written |> List.filter (fun (_, turn, _) -> unasked.Contains turn.Id)
            printfn $"  on the {unasked.Count} lines the question left alone: told {same |> List.filter (fun (number, _, _) -> both told number) |> List.length}"

            // The build's own yes, when more truths wait than the one the line was written for.
            for number, turn, page in written do
                if asked page then
                    match truthsAsked turn |> List.map fst |> List.distinct with
                    | [ only ] when only = turn.Truth -> ()
                    | _ ->
                        let isOther = either (others false number) number
                        printfn $"    b{number} {turn.Id}: more waited; asked %A{truthsAsked turn}; tells the other: {isOther}"

            for number, turn, _ in written do
                let isTold = both told number
                if (kind = "ask") <> isTold then
                    printfn $"    b{number} {turn.Id} told={isTold} | {turn.Truth} | {turn.Input}"

if fsi.CommandLineArgs[1] = "write" then write () else count ()
