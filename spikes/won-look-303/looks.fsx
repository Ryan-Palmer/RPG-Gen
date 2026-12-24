// #303 offline (no model). Turn pages of story runs, out of a fight, on which a looking skill was rolled: whether a
// clue was on offer and found, and (with --dump <folder>) one block of text for each page a reader must judge.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/won-look-303/looks.fsx [--dump <file>] <run> [<run>...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1 |> List.ofArray

let dumpTo, runs =
    match args with
    | "--dump" :: file :: rest -> Some file, rest
    | rest -> None, rest

let looking =
    set
        [ Investigation; Perception; Insight; History; Arcana; Religion; Nature; Survival; Medicine ]

type Look =
    { Who: string
      Intent: string
      Skill: Skill
      Dc: int
      Won: bool }

type Row =
    { Id: string
      Before: World
      Page: Page
      Offers: Clue list
      Found: Clue list
      Looks: Look list }

let name (world: World) who =
    World.tryCharacter who world |> Option.map _.Name |> Option.defaultValue "?"

let rows =
    [ for run in runs do
          match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) with
          | Error problem -> failwithf "%A" problem
          | Ok stories ->
              for story, seed, pages in stories do
                  let worlds =
                      pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                  for before, after, page in List.zip3 (List.truncate pages.Length worlds) (List.tail worlds) pages do
                      if page.Number > 0 && page.Round.IsNone && before.Combat.IsNone then
                          let looks =
                              page.Rolls
                              |> List.choose (function
                                  | Checked(who, SkillCheck skill, dc, _, won) when looking.Contains skill ->
                                      let intent =
                                          page.Actions
                                          |> List.tryFind (fun action ->
                                              action.Actor = who
                                              && (match action.Kind with
                                                  | Check(_, SkillCheck asked, _, _, _) -> asked = skill
                                                  | _ -> false))
                                          |> Option.map _.Intent
                                          |> Option.defaultValue ""

                                      Some
                                          { Who = name before who
                                            Intent = intent
                                            Skill = skill
                                            Dc = dc
                                            Won = won }
                                  | _ -> None)

                          { Id = $"{run}|{story}|{seed}|{page.Number}"
                            Before = before
                            Page = page
                            Offers = Notebook.cluesOnOffer before page.Number |> List.map snd
                            Found =
                              after.Notebook.Secrets
                              |> List.collect _.Clues
                              |> List.filter (fun clue -> clue.FoundOn = Some page.Number)
                            Looks = looks } ]

let won row = row.Looks |> List.exists _.Won
let offered row = not row.Offers.IsEmpty
let found row = not row.Found.IsEmpty

let line label picked =
    let hits = picked |> List.filter found |> List.length
    printfn "%-44s %4d pages, clue found on %3d (%.0f%%)" label (List.length picked) hits (100.0 * float hits / float (max 1 picked.Length))

printfn "%d turn pages out of a fight" rows.Length
let looks = rows |> List.filter (fun row -> not row.Looks.IsEmpty)
line "won look, clue on offer" (looks |> List.filter (fun row -> won row && offered row))
line "won look, no clue on offer" (looks |> List.filter (fun row -> won row && not (offered row)))
line "all looks lost, clue on offer" (looks |> List.filter (fun row -> not (won row) && offered row))
line "all looks lost, no clue on offer" (looks |> List.filter (fun row -> not (won row) && not (offered row)))
line "no looking roll, clue on offer" (rows |> List.filter (fun row -> row.Looks.IsEmpty && offered row))

for skill, group in looks |> List.filter (fun row -> won row && offered row) |> List.groupBy (fun row -> (row.Looks |> List.find _.Won).Skill) do
    line $"  won, offered, {skill}" group

let siteWords (world: World) (site: ClueSite) =
    match site with
    | AtPlace place -> "place: " + (world.Locations.TryFind place |> Option.map _.Name |> Option.defaultValue "?")
    | WithPerson who -> "person: " + name world who
    | OnThing thing -> "thing: " + (World.tryItem thing world |> Option.map _.Name |> Option.defaultValue "?")
    | Anywhere _ -> "anywhere"

let flat (text: string) = text.ReplaceLineEndings " "

// Won looks without a clue (offered or not), and lost looks with one.
let toRead =
    looks |> List.filter (fun row -> won row <> found row)

dumpTo
|> Option.iter (fun file ->
    use out = new StreamWriter(file)

    for row in toRead do
        let group =
            match won row, offered row with
            | true, true -> "WON-MISS"
            | true, false -> "WON-NOOFFER"
            | false, _ -> "LOST-FOUND"

        fprintfn out "## %s %s" group row.Id
        fprintfn out "PLACE: %s" (row.Before.Locations.TryFind row.Before.PartyLocation |> Option.map (fun place -> $"{place.Name}: {flat place.Description}") |> Option.defaultValue "?")
        for clue in row.Offers do
            fprintfn out "ON OFFER (%s): %s" (siteWords row.Before clue.Site) (flat clue.Text)
        for clue in row.Found do
            fprintfn out "FOUND: %s" (flat clue.Text)
        fprintfn out "INPUT: %s" (flat row.Page.Input)
        for look in row.Looks do
            fprintfn out "LOOK: %s, %A DC %d, %s: %s" look.Who look.Skill look.Dc (if look.Won then "WON" else "lost") look.Intent
        let others =
            row.Page.Rolls |> List.choose (function
                | Checked(_, SkillCheck skill, _, _, _) when looking.Contains skill -> None
                | Checked(who, check, _, _, ok) -> Some $"""{name row.Before who} {check} {(if ok then "won" else "lost")}"""
                | _ -> None)
        if not others.IsEmpty then fprintfn out "OTHER ROLLS: %s" (String.concat "; " others)
        fprintfn out "BEAT: %s" (flat row.Page.Beat)
        fprintfn out "OPS: %s\n" (row.Page.Requested |> List.map (fun op -> let text = (sprintf "%A" op |> flat) in System.Text.RegularExpressions.Regex.Replace(text, " +", " ") |> fun t -> t.Substring(0, min 160 t.Length)) |> String.concat " / "))

printfn "to read: %A" (toRead |> List.countBy (fun row -> won row, offered row))
