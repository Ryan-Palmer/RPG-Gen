/// The longest requests of the saved stories (#594), no model: every request that holds the state, built again before every
/// page of every saved run, and once more for a party of four with the longest lines a hero may have. Prints letters only,
/// never a name or a line. With a file, writes a hash of each request there: two builds that send the same requests write
/// the same file.
///   dotnet build RPGGen.slnx
///   dotnet fsi spikes/longest-594/longest.fsx <evals/runs> [hashes.txt]
#load "../refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Engine

let runs, hashes =
    match fsi.CommandLineArgs |> List.ofArray |> List.tail with
    | [ runs ] -> runs, None
    | [ runs; file ] -> runs, Some file
    | _ -> failwith "usage: longest.fsx <evals/runs> [hashes.txt]"

type Row =
    { Page: Page
      Scenario: string
      Seed: int }

let stories =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.Parallel.collect (fun run ->
        let file = Path.Combine(run, "pages.jsonl")

        if not (File.Exists file) then
            [||]
        else
            File.ReadLines file
            |> Seq.choose (fun line ->
                try
                    Json.deserialize<Row> line |> Result.toOption
                with _ ->
                    None)
            |> Seq.groupBy (fun row -> row.Scenario, row.Seed)
            |> Seq.map (fun ((scenario, seed), rows) ->
                $"{Path.GetFileName run}/{scenario}-{seed}",
                rows |> Seq.map _.Page |> Seq.sortBy _.Number |> Seq.toList)
            |> Seq.toArray)

let requests (world: World) (pages: Page list) =
    let seen = PlayersView.seen pages "" world

    [ "resolver's state", Slice.resolversState false world pages
      "narrator's state", Slice.narratorsState false seen pages
      "interpreter's state", (Interpret.view world pages).Slice
      "plot step",
      NotebookPrompts.plotUser
          world
          pages
          { Secret = true
            Clock = true
            Scene = true }
          None
      match world.Arc with
      | None -> ()
      | Some arc ->
          "reviser", ArcPrompts.reviseUser world pages arc (ActBreak 1)
          "act's routes", ArcPrompts.routesUser None world pages arc arc.Beats

          for act in List.tryLast arc.Acts |> Option.toList do
              "act writer", ArcPrompts.detailUser None world pages arc act
              "nights", NightPrompts.nightsUser world pages arc act [] arc.Cast ]

/// Four heroes with the longest looks, concept and state that a line may have, and eight things each.
let withLongHeroes (world: World) =
    let line = String.replicate 60 "word " |> _.Trim()
    let first = world.Characters[world.Party.Head]

    let heroes =
        [ for number in 1..4 ->
              { first with
                  Id = CharacterId $"hero-{number}"
                  Name = $"Hero {number}"
                  Visual = line
                  Concept = line
                  Description = line } ]

    let things =
        [ for hero in heroes do
              for item in world.Items.Values |> Seq.truncate 8 do
                  { item with
                      Id = ItemId $"{Id.character hero.Id}-{Id.item item.Id}"
                      Holder = HeldBy hero.Id } ]

    { world with
        Party = heroes |> List.map _.Id
        Characters = (world.Characters, heroes) ||> List.fold (fun all hero -> all.Add(hero.Id, hero))
        Items = (world.Items, things) ||> List.fold (fun all item -> all.Add(item.Id, item)) }

let hash (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString |> _.Substring(0, 16)

let measured =
    stories
    |> Array.Parallel.collect (fun (story, pages) ->
        [| for count in 1 .. pages.Length do
               try
                   let before = List.truncate count pages
                   let world = Evolve.ofPages before

                   for kind, text in requests world before do
                       $"{story} {count} {kind}", kind, text.Length, hash text

                   if count = pages.Length then
                       for kind, text in requests (withLongHeroes world) before do
                           $"{story} {count} long heroes: {kind}", $"long heroes: {kind}", text.Length, hash text
               with _ ->
                   $"{story} {count}", "cannot be read", 0, "" |])

printfn "%d stories, %d pages" stories.Length (stories |> Array.sumBy (fun (_, pages) -> pages.Length))

for kind, some in measured |> Array.groupBy (fun (_, kind, _, _) -> kind) do
    let lengths = some |> Array.map (fun (_, _, letters, _) -> letters) |> Array.sortDescending
    printfn "%-34s %6d requests; longest %A" kind some.Length (Array.truncate 3 lengths |> List.ofArray)

hashes
|> Option.iter (fun file ->
    File.WriteAllLines(file, measured |> Array.map (fun (where, _, letters, hash) -> $"{where}\t{letters}\t{hash}")))
