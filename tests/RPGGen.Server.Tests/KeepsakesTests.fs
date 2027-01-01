module RPGGen.Server.Tests.KeepsakesTests

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private thing name description kind =
    { Id = ItemId "thing"
      Name = name
      Kind = kind
      Description = description
      Holder = HeldBy(CharacterId "mira")
      Quantity = 1
      Tags = Set.empty }

/// The fixture's story in a folder of its own, and a painter that writes the fake plate.
let private withStory
    (work: Store.StoriesRoot -> string -> Keepsakes.Bench -> NewMusic.Painter -> Task<unit>)
    : Task<unit> =
    task {
        let folder = Directory.CreateTempSubdirectory "rpggen-things-test-"

        try
            let source = Path.Combine(__SOURCE_DIRECTORY__, "..", "fixtures", "silver-compass")
            let id = "silver-compass"
            let story = Directory.CreateDirectory(Path.Combine(folder.FullName, id)).FullName

            File.Copy(Path.Combine(source, "story.json"), Path.Combine(story, "story.json"))

            // Mira's rope is one of its own here.
            let pages = File.ReadAllText(Path.Combine(source, "pages.jsonl"))

            let own =
                pages.Replace(
                    "\"Name\":\"Rope\",\"Kind\":\"Gear\",\"Description\":\"\"",
                    "\"Name\":\"Singing Rope\",\"Kind\":\"Gear\",\"Description\":\"It hums at night.\""
                )

            Expect.notEqual own pages "the fixture has the rope"
            File.WriteAllText(Path.Combine(story, "pages.jsonl"), own)

            let root, bench = Store.StoriesRoot folder.FullName, Keepsakes.bench true

            do!
                work
                    root
                    story
                    bench
                    (Keepsakes.painter root (Voice.silent ()) (Pictures.fakeFace TimeSpan.Zero) bench ignore)
        finally
            folder.Delete true
    }

let private painted (story: string) =
    let things = Path.Combine(story, "things")
    if Directory.Exists things then Directory.GetFiles things |> Array.length else 0

/// Paint until there is nothing more: how many.
let rec private all (painter: NewMusic.Painter) (count: int) : Task<int> =
    task {
        match! painter ignore CancellationToken.None with
        | Some _ when count < 20 -> return! all painter (count + 1)
        | _ -> return count
    }

[<Tests>]
let tests =
    testList
        "the pictures of a story's own things (#649)"
        [ test "a thing that says more than its kind is painted, from its own words; an ordinary one is not" {
              let words name description kind = Keepsakes.words (thing name description kind)
              Expect.isNone (words "Rope" "Fifty feet of it." Gear) "the plain word"
              Expect.isNone (words "scavenger-pouch" "" Gear) "nothing is known of it, and a pouch has a picture"
              Expect.equal (words "humming-shard" "" Gear) (Some "humming shard. ") "nothing shared shows it"

              Expect.equal
                  (words "Thug's Scimitar" "A notched blade." (Weapon "scimitar"))
                  None
                  "without its owner it is a plain scimitar"

              Expect.equal
                  (words "Stubborn Compass" "It points at the sea." Gear)
                  (Some "Stubborn Compass. It points at the sea.")
                  "its own words"
          }

          testTask "each is painted once, in the story being played, and again when it is asked" {
              do!
                  withStory (fun root story bench painter ->
                      task {
                          let! none = all painter 0
                          Expect.equal none 0 "no story is being played"
                          bench.Latest.Value <- "silver-compass"
                          let! first = all painter 0
                          Expect.isGreaterThan first 0 "the story has things of its own"
                          Expect.equal (painted story) first "a file each"
                          let! more = all painter 0
                          Expect.equal more 0 "once"

                          let file = Directory.GetFiles(Path.Combine(story, "things"))[0]
                          let name = Path.GetFileName file
                          let id = name[.. name.LastIndexOf '-' - 1]
                          bench.Again.TryAdd(("silver-compass", id), ()) |> ignore
                          let! again = all painter 0
                          Expect.equal (again, painted story) (1, first + 1) "another take, beside the first"
                          Expect.isTrue (File.Exists(file.Replace(".1.png", ".2.png"))) "the second"
                          Expect.isOk (Store.load root "silver-compass") "the story is as it was"
                      })
          }

          testTask "one that cannot be painted is not tried for ever" {
              do!
                  withStory (fun root _ bench _ ->
                      task {
                          let broken =
                              { Pictures.fakeFace TimeSpan.Zero with
                                  PaintThing = fun _ _ _ _ -> Task.FromResult(Error "the workflow broke") }

                          let painter = Keepsakes.painter root (Voice.silent ()) broken bench ignore
                          bench.Latest.Value <- "silver-compass"

                          let! count = all painter 0
                          Expect.equal (count, bench.Failed.Count) (1, 1) "tried once"
                      })
          } ]
