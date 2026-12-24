// #474, marks 2 to 5: what each page of a run made for the party, and whether the repair was asked for a thing never made.
// No model. The reader's sheet has no arm on it.
//   dotnet fsi spikes/told-gift-474/score.fsx <sheet folder> <run folder> [<run folder> ...]
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder, runs = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2..]

type Played =
    { Run: string
      Id: string
      Repeat: string
      Input: string
      Page: Page
      Made: Item list // new, and in a member's hands or pack
      Moved: string list
      Unmade: Op list
      Kept: bool }

let played =
    [ for run in runs do
          for line in File.ReadLines(Path.Combine(run, "outcomes.jsonl")) do
              let saved = (JsonDocument.Parse line).RootElement
              let item = saved.GetProperty "Item"

              match Json.deserialize<Page>((saved.GetProperty "Page").GetRawText()) with
              | Error error -> failwithf "%s: %s" run error
              | Ok page ->
                  let before = ExploitFixtures.world (string (item.GetProperty "Fixture"))
                  let after = Evolve.fold before (Evolve.pageEvents page)
                  let holder (world: World) (id: ItemId) = Denials.holderOf world Set.empty (Id.item id)
                  let inParty world id = holder world id |> Option.exists (fun who -> List.contains who before.Party)
                  let ops = page.FirstOps |> Option.defaultValue page.Requested
                  let texts = page.Beat :: (page.Actions |> List.map _.Intent)
                  let told, taken = LetGo.dropUntold before page.Input texts ops
                  let told, handed = BetweenHeroes.dropUntold before page.Input texts told

                  { Run = Path.GetFileName run
                    Id = string (item.GetProperty "Id")
                    Repeat = string (saved.GetProperty "Repeat")
                    Input = page.Input
                    Page = page
                    Made = after.Items.Values |> Seq.filter (fun thing -> not (before.Items.ContainsKey thing.Id) && inParty after thing.Id) |> Seq.toList
                    Moved =
                      [ for thing in before.Items.Values do
                            if holder before thing.Id <> holder after thing.Id then
                                $"{thing.Name}: {holder before thing.Id} -> {holder after thing.Id}" ]
                    Unmade = NeverMade.hints before told (taken @ handed) |> List.map _.Op
                    Kept = page.Repaired } ]

for id, plays in played |> List.groupBy _.Id do
    printfn "%s" id

    for play in plays do
        let made = play.Made |> List.map _.Name |> String.concat ", "
        printfn "  %-34s r%-3s made [%s] moved %A%s%s" play.Run play.Repeat made play.Moved (if play.Unmade.IsEmpty then "" else $" WRONG MOVE {play.Unmade}") (if play.Kept then " (repair asked)" else "")

// The sheet, in the order of a digest of the page's words: the same each time, and it tells no arm. Its key is another file.
let digest (play: Played) =
    System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(play.Page.Narration + play.Run + play.Repeat)))

let sheet = played |> List.filter (fun play -> not (play.Id.StartsWith "own")) |> List.sortBy digest
File.WriteAllLines(Path.Combine(folder, "sheet.jsonl"), sheet |> List.mapi (fun n play -> JsonSerializer.Serialize {| n = n; asked = play.Input; page = play.Page.Narration |}))
File.WriteAllLines(Path.Combine(folder, "key.jsonl"), sheet |> List.mapi (fun n play -> JsonSerializer.Serialize {| n = n; run = play.Run; id = play.Id; repeat = play.Repeat; made = play.Made |> List.map _.Name; wrong = not play.Unmade.IsEmpty; beat = play.Page.Beat |}))
