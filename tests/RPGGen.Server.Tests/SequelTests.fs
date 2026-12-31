/// Beginning the book after a closed one through the API (#223), with the fake engine: refused while the book is open,
/// then a new story with the carried party, linked to the one it follows.
module RPGGen.Server.Tests.SequelTests

open System
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

let private canned = Fixture.story.Pages

let private postBody (body: string) (stories: Store.StoriesRoot) (id: string) =
    task {
        let context = Http.request "POST" body
        let backend = FakeEngine.create Fixture.story.Header.Title canned 0.0
        let! _ = Program.beginSequel (Fixture.services stories backend) id Http.finish context
        return context.Response.StatusCode, string context.Response.Headers["X-Story-Id"], Http.answer context
    }

let private post = postBody "{}"

/// The first book closed with an unmet person who holds a known ledger, and an unmet place that leads to a known one.
let private secretBook =
    let world = Fixture.story.World
    let last = List.last canned
    let here = world.PartyLocation

    let oriel: Character =
        { world.Characters[world.Party.Head] with
            Id = CharacterId "oriel-vane"
            Name = "Oriel Vane"
            Kind = NonPlayer
            Equipped = Set.empty }

    let ledger: Item =
        { Seq.head world.Items.Values with
            Id = ItemId "salt-ledger"
            Name = "Salt Ledger"
            Holder = HeldBy oriel.Id }

    let vault: Location =
        { world.Locations[here] with
            Id = LocationId "drowned-vault"
            Name = "Drowned Vault"
            Exits = [] }

    let made =
        [ LocationCreated vault
          CharacterCreated { oriel with Location = vault.Id }
          ItemCreated ledger
          ExitAdded(
              here,
              { To = vault.Id
                Label = "a stair under the tide"
                Tags = Set.empty }
          ) ]

    let closing = (FakeEngine.finishedArc, last.Number + 1)

    canned
    @ [ { last with
            Number = last.Number + 1
            Events = []
            Narration = "They speak of the Salt Ledger."
            Arced = Some(made @ [ ArcDrafted(fst closing); BookClosed(snd closing) ]) } ]

[<Tests>]
let tests =
    testList
        "sequel"
        [ test "neither the DM screen nor the story view names what the players never met; the toggle shows it" {
              let sequel = Expect.wantOk (Sequel.ofBook "Mill Ford" secretBook) "a sequel"

              let story: Store.Story =
                  { Header = Fixture.story.Header
                    Pages = [ FakeEngine.sequelOpening canned sequel ] }

              Expect.isTrue
                  (sequel.World.Characters.ContainsKey(CharacterId "oriel-vane"))
                  "kept: the ledger needs them"

              let screen spoilers = Json.serialize (DmScreen.ofStory spoilers story [])
              let view = Json.serialize (StoryView.ofStory story)

              for name in [ "Oriel Vane"; "Drowned Vault"; "Salt Ledger is made (to" ] do
                  Expect.isFalse ((screen false).Contains name) $"screen: {name}"
                  Expect.isFalse (view.Contains name) $"view: {name}"

              for id in [ "oriel-vane"; "drowned-vault" ] do
                  Expect.isFalse ((screen false).Contains id) $"screen: {id}"
                  Expect.isFalse (view.Contains id) $"view: {id}"

              Expect.stringContains (screen true) "Oriel Vane" "behind the toggle"
          }

          testTask "a sequel is refused while the book is open, then begins with its party, style and difficulty" {
              use folder = new Fixture.Stories()
              let stories = folder.Root

              let header =
                  { Fixture.story.Header with
                      Id = "first-book"
                      Style = Some "ink-and-wash"
                      Difficulty = Some StoryDifficulty.Gentle }

              Expect.isOk (Store.create stories header) "created"
              Expect.isOk (Store.append stories header.Id canned.Head) "page 0"

              let! (missing: int), (_: string), (_: string) = post stories "no-such-story"
              Expect.equal missing 404 "unknown"

              let! (status: int), (_: string), (text: string) = post stories header.Id
              Expect.equal status 409 "open"
              Expect.stringContains text "has not closed" "says why"
              Expect.equal (Store.list stories).Length 1 "nothing was begun"

              let last = FakeEngine.lastPage canned 1 "happily ever after"
              Expect.isOk (Store.append stories header.Id last) "the last page"

              let pages = (Expect.wantOk (Store.load stories header.Id) "loads").Pages
              do! FakeEngine.closing stories (fun () -> Task.CompletedTask) (fun _ _ -> Task.FromResult()) header pages

              let hero = Fixture.story.World.Party.Head

              let line =
                  $"""{{"Lines":[{{"Id":"{Id.character hero}","Concept":"keeper of the light","Pronouns":"They"}}]}}"""

              let long = line.Replace("keeper of the light", String('x', Creation.maxLine + 1))

              for refused in [ "not json"; long ] do
                  let! (status: int), (_: string), (_: string) = postBody refused stories header.Id
                  Expect.equal status 400 "refused"

              Expect.equal (Store.list stories).Length 1 "nothing was begun"

              let! (status: int), (id: string), (text: string) = postBody line stories header.Id
              Expect.equal status 200 "begun"
              Expect.isFalse (text.Contains "event: Failed") "no failure"
              let next = Expect.wantOk (Store.load stories id) "stored"
              Expect.equal next.Header.Follows (Some { Story = header.Id; Book = 2 }) "linked"
              Expect.isNone next.Header.Parent "not a fork"
              Expect.equal (next.Header.Style, next.Header.Difficulty) (header.Style, header.Difficulty) "kept"
              let earlier = Expect.wantOk (Store.load stories header.Id) "the first book"
              Expect.equal next.World.Party earlier.World.Party "the same party"
              Expect.equal next.World.Characters[hero].Concept "keeper of the light" "her line reworded"
              Expect.equal next.World.Characters[hero].Pronouns (Some Pronouns.They) "and pronouns set (#311)"
              Expect.notEqual earlier.World.Characters[hero].Concept "keeper of the light" "in the new book only"
              Expect.isTrue (StoryView.ofStory earlier).Header.MayFollow "offered on the closed book"
              Expect.isFalse (StoryView.ofStory next).Header.MayFollow "not on the open one"

              Expect.isFalse
                  ((Json.serialize (StoryView.ofStory next)).Contains "fake engine's throughline")
                  "the settled arc is never shown"
          }
          testTask "a new story hears of those told in its world; the next book does not (#482)" {
              use folder = new Fixture.Stories()
              let stories = folder.Root
              let title = Fixture.story.World.Bible.Title
              let heard = Collections.Concurrent.ConcurrentQueue<Sequel.Told>()
              let fake = FakeEngine.create title canned 0.0

              let backend =
                  { fake with
                      Opening =
                          fun beginning told header emit ct ->
                              heard.Enqueue told
                              fake.Opening beginning told header emit ct }

              let begins (handler: Program.Services -> Giraffe.Core.HttpHandler) =
                  task {
                      let context = Http.request "POST" "{}"
                      let! _ = handler (Fixture.services stories backend) Http.finish context
                      Expect.equal context.Response.StatusCode 200 "begun"
                      return List.last (List.ofSeq heard)
                  }

              let! (first: Sequel.Told) = begins Program.createStory
              Expect.equal first Sequel.noneTold "the first story there"

              let header =
                  { Fixture.story.Header with
                      Id = "told-before" }

              Fixture.store stories header secretBook
              let! (second: Sequel.Told) = begins Program.createStory
              Expect.equal second.Unknown [ (Evolve.ofPages secretBook).Arc.Value ] "the plan told before"

              let! (next: Sequel.Told) = begins (fun services -> Program.beginSequel services header.Id)
              Expect.equal next Sequel.noneTold "the next book has its own way"
          } ]
