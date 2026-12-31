// Saved fights under the two rules of claude/foes-read-2. No model. dotnet fsi spikes/foes-read/apart.fsx <runs folder>
// BAND: the pages on which a band gathered, and who strikes whom. UP: the pages on which a hero struck one of a band that had given up,
// and who takes up the fight. APART: every other page with two blows at one foe, as if that foe were a band's leader, where the words
// would send a blow elsewhere. Those are to be read: a line that means one foe should not be among them.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = fsi.CommandLineArgs[1]

let stories =
    Directory.GetDirectories root
    |> List.ofArray
    |> List.filter (fun run ->
        let name = Path.GetFileName run

        File.Exists(Path.Combine(run, "pages.jsonl"))
        && not (name.Contains "mechanics" || name.Contains "sheet"))
    |> List.collect (fun run ->
        File.ReadLines(Path.Combine(run, "pages.jsonl"))
        |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> Seq.toList
        |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
        |> List.map (fun ((scenario, _), saved) ->
            $"{Path.GetFileName run} {scenario}", saved |> List.map _.Page |> List.sortBy _.Number))

/// What was found on a page: its kind, the player's line with the foe (each pair once), and the text to read.
type Found =
    { Kind: string
      Key: string
      Text: string }

let blows (party: CharacterId list) (spread: PlannedAction list) (page: Page) =
    List.zip page.Actions spread
    |> List.filter (fun (was, _) -> was.Kind.IsAttack && List.contains was.Actor party)
    |> List.map (fun (was, now) ->
        let mark = if was.Kind = now.Kind then " " else "*"
        $"\n   {mark} {was.Intent} -> {Combat.struckAt now |> List.map Id.character}")
    |> String.concat ""

let onPage name (before: World) (after: World) (page: Page) =
    let events = Evolve.pageEvents page
    let bands = events |> List.filter _.IsBandGathered
    let line = $"{name} p{page.Number} | {page.Input}"
    let up = Bands.roused before events

    let asLeader (target: CharacterId) =
        BandGathered
            { Called = ""
              Leader = target
              LeaderCalled = World.characterName after target
              Others = [ CharacterId "x-2"; CharacterId "x-3" ]
              HungBack = false }

    let struckTwice =
        page.Actions
        |> List.filter (fun action -> action.Kind.IsAttack && List.contains action.Actor after.Party)
        |> List.collect Combat.struckAt
        |> List.countBy id
        |> List.filter (fun (_, count) -> count > 1)
        |> List.map fst

    [ if not bands.IsEmpty then
          { Kind = "BAND"
            Key = line
            Text = line + blows after.Party (Bands.spread after page.Input bands page.Actions) page }
      if not up.IsEmpty then
          { Kind = "UP"
            Key = line
            Text = $"{line} {up |> List.map Id.character}" }
      if bands.IsEmpty then
          for target in struckTwice do
              let spread = Bands.spread after page.Input [ asLeader target ] page.Actions

              { Kind = (if spread = page.Actions then "SAME" else "APART")
                Key = page.Input + Id.character target
                Text = line + blows after.Party spread page } ]

let found =
    stories
    |> List.collect (fun (name, pages) ->
        ((Evolve.empty, []), pages)
        ||> List.fold (fun (before, found) page ->
            let after = Evolve.fold before (Evolve.pageEvents page)
            after, (if page.Number > 0 then onPage name before after page else []) :: found)
        |> snd
        |> List.rev
        |> List.concat)
    |> List.distinctBy (fun one -> one.Kind, one.Key)

for one in found |> List.filter (fun one -> one.Kind <> "SAME") do
    printfn "%s | %s" one.Kind one.Text

printfn "%d stories: %A" stories.Length (found |> List.countBy _.Kind)
