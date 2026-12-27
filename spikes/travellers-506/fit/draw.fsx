// #506, step 1 on paper: 24 saved pages in the open where nobody is and every look is lost, and a row that code draws for each. No model.
//   dotnet fsi draw.fsx pages <runs folder>          writes key.jsonl, .run/506/page-NN.md and .run/506/pick.md (for the picker)
//   dotnet fsi draw.fsx sheets <runs folder>         reads picks.txt too; writes the four readers' sheets, .run/506/reader-1.md to -4.md
#load "../../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open RPGGen.Core
open RPGGen.Core.Tables
open RPGGen.Engine
open RPGGen.Eval

type Key =
    { Item: int; Run: string; Story: string; Page: int; Place: string; Setting: string; Hour: string; Weather: string; Drawn: string; Town: string }

type Found =
    { Slow: bool; Group: string; Key: Key; Before: string; Input: string; Narration: string }

let here = __SOURCE_DIRECTORY__
let scratch = Directory.CreateDirectory(Path.Combine(here, "../../../.run/506")).FullName
let step, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let order (text: string) =
    SHA256.HashData(Text.Encoding.UTF8.GetBytes("506-fit:" + text)) |> Convert.ToHexString

let list (file: string) =
    File.ReadAllLines(Path.Combine(here, file)) |> Array.toList |> List.filter (fun line -> line <> "" && not (line.StartsWith "#"))

let settings = list "open.txt" |> List.map (fun line -> let cut = line.LastIndexOf '=' in line[.. cut - 1], line[cut + 1 ..]) |> Map

let pagesOf (run: string) (story: StoryJudge.Story) =
    let isSlow = run.Contains "511-stories" || run.Contains "481"
    let worlds = story.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed story.Pages do
          let world = worlds[index + 1]

          let looks =
              page.Rolls
              |> List.choose (function
                  | Checked(_, SkillCheck(Perception | Investigation | Survival), _, _, isWon) -> Some isWon
                  | _ -> None)

          let isAlone =
              World.present world |> List.forall (fun person -> person.Kind <> NonPlayer || person.Life = Dead)

          if page.Number > 0 && page.Round.IsNone && isAlone && not looks.IsEmpty && not (List.contains true looks)
             && (Dangers.live (List.truncate (index + 1) story.Pages) world).IsNone then
              let place: Location = world.Locations[world.PartyLocation]

              match settings.TryFind place.Name with
              | None -> ()
              | Some setting ->
                  let town =
                      world.Locations.Values
                      |> Seq.map (fun (other: Location) -> other.Name)
                      |> Seq.filter (fun name -> name <> place.Name)
                      |> Seq.sortBy order
                      |> Seq.tryHead

                  { Slow = isSlow
                    Group = (if isSlow || run.Contains "clocks-s2" then $"{story.Scenario}/{story.Seed}" else story.Scenario)
                    Before = story.Pages[index - 1].Narration
                    Input = page.Input
                    Narration = page.Narration
                    Key =
                      { Item = 0
                        Run = run
                        Story = $"{story.Scenario}/{story.Seed}"
                        Page = page.Number
                        Place = place.Name
                        Setting = setting
                        Hour = Illustrate.partOfDay world.Clock
                        Weather = world.Weather
                        Drawn = ""
                        Town = defaultArg town "the next town" } } ]

let all =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder

          if String.CompareOrdinal(run, "20261223") >= 0 && run.StartsWith "2026" && not (run.Contains "new") && File.Exists(Path.Combine(folder, "pages.jsonl")) then
              match StoryJudge.readStories folder with
              | Ok stories -> yield! stories |> List.collect (pagesOf run)
              | Error _ -> () ]
    |> List.distinctBy (fun found -> found.Input + found.Narration)

/// One page a story, by hash; the slow stories first, then one a scenario of the other runs, no place more than four times
/// (the slow stories may go over it).
let drawn =
    let firsts =
        all
        |> List.groupBy (fun found -> found.Slow || found.Key.Run.Contains "clocks-s2", found.Group)
        |> List.map (fun ((isSlow, group), pages) -> isSlow, group, pages |> List.minBy (fun found -> order $"{found.Key.Run}/{found.Key.Story}/{found.Key.Page}"))
        |> List.sortBy (fun (isSlow, group, _) -> not isSlow, order group)

    ([], firsts)
    ||> List.fold (fun taken (isSlow, _, found) ->
        let sameplace = taken |> List.filter (fun other -> other.Key.Place = found.Key.Place) |> List.length
        if List.length taken < 24 && (isSlow || sameplace < 4) then taken @ [ found ] else taken)

let carry = list "../carry.txt" |> List.map (fun line -> line.Split(' ')[0], line.Split(' ')[1])
let rowOf id = OnTheRoad.met |> List.find (fun row -> row.Id = id)

/// The rows that code could draw at any place: nothing in the state says what land a place has.
let rows =
    carry |> List.filter (fun (id, where) -> where = "foot" && (rowOf id).Land.IsNone) |> List.map fst |> List.sortBy order

let items =
    drawn |> List.mapi (fun index found -> { found with Key = { found.Key with Item = index + 1; Drawn = rows[index % rows.Length] } })

let told (key: Key) id =
    (rowOf id).Told.Value.Replace("{place}", key.Town)

let pageText (found: Found) =
    $"Place: {found.Key.Place}, {found.Key.Hour}. Weather: {found.Key.Weather}.\n\nTHE PAGE BEFORE\n{found.Before}\n\nTHE PLAYER WROTE\n{found.Input}\n\nTHIS PAGE\n{found.Narration}"

let write name (text: string) = File.WriteAllText(Path.Combine(scratch, name), text)

if step = "pages" then
    File.WriteAllText(Path.Combine(here, "key.jsonl"), items |> List.map (_.Key >> Json.serialize) |> String.concat "\n")
    let others =
        OnTheRoad.met
        |> List.filter (fun row -> not row.People.IsEmpty && row.Kind <> Rows.MetKind.Threat && row.Told.IsSome && not (carry |> List.contains (row.Id, "foot")))

    let pages = items |> List.map (fun found -> $"## PAGE {found.Key.Item}\n\n{pageText found}") |> String.concat "\n\n"
    let people = others |> List.map (fun row -> $"- {row.Id}: {row.Told.Value}") |> String.concat "\n"
    write "pick.md" $"# People\n\n{people}\n\n# Pages\n\n{pages}"
    printfn $"{all.Length} pages, {items.Length} drawn, {others.Length} others, rows {rows}"
    for found in items do printfn $"{found.Key.Item} {found.Key.Run} {found.Key.Story} p{found.Key.Page} | {found.Key.Place} ({found.Key.Setting}), {found.Key.Hour} | {found.Key.Drawn}"
else
    let picks = list "picks.txt" |> List.map (fun line -> int (line.Split(' ')[0]), line.Split(' ')[1]) |> Map

    // Each reader sees each page once. Readers 1 and 2 read the drawn person where readers 3 and 4 read the picked one.
    for reader in 1..4 do
        let cases =
            items
            |> List.sortBy (fun found -> order $"reader-{reader}-{found.Key.Item}")
            |> List.map (fun found ->
                let isDrawn = (order $"side-{found.Key.Item}" < "8") = (reader <= 2)
                let person = if isDrawn then found.Key.Drawn else picks[found.Key.Item]
                $"## CASE {found.Key.Item}\n\n{pageText found}\n\nTHEN THIS\n{told found.Key person}")

        write $"reader-{reader}.md" (String.concat "\n\n" cases)

    for found in items do
        printfn $"""{found.Key.Item} readers 1 and 2 have the {(if order $"side-{found.Key.Item}" < "8" then "drawn" else "picked")} person"""
