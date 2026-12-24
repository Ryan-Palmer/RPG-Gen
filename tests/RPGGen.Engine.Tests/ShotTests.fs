/// The shot line written from the finished page (#371, #372, docs/design/picture-moment.md), with a fake server.
module RPGGen.Engine.Tests.ShotTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Core.ShotLine
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

/// Gives one answer to every call, and keeps the requests.
type private Server(status: HttpStatusCode, answer: string) =
    inherit HttpMessageHandler()
    let bodies = ConcurrentQueue<string>()
    member _.Bodies = List.ofSeq bodies

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            bodies.Enqueue body

            let reply =
                Json.serialize
                    {| id = "shot"
                       ``object`` = "chat.completion"
                       created = 0
                       model = Llm.defaults.Model
                       choices =
                        [ {| index = 0
                             finish_reason = "stop"
                             message =
                              {| role = "assistant"
                                 content = answer |} |} ] |}

            return
                new HttpResponseMessage(
                    status,
                    Content = new StringContent(reply, System.Text.Encoding.UTF8, "application/json")
                )
        }

let private mira, bram = CharacterId "mira", CharacterId "bram"
let private people = [ mira; bram; tam ] |> List.map (fun id -> world.Characters[id])

let private draft: Draft =
    { Act =
        { Who = mira
          Does = "Pulls a silver compass out of the wet shingle" }
      Others =
        [ { Who = bram
            Does = "Bram bends over her shoulder" } ]
      Distance = CloseUp
      Mood = "sudden hope" }

let private lineOf draft = Expect.wantOk (shot people draft) "a line"

let private lurker =
    { world.Characters[tam] with
        Id = CharacterId "grey-lurker"
        Name = "Grey Lurker"
        Concept = "lurker-concept"
        Tags = Set [ "hidden" ] }

let private hidden = Evolve.fold world [ CharacterCreated lurker ]
let private pages = [ { blank 0 with Events = setupEvents } ]

let private asked (server: Server) (seen: World) narration last =
    task {
        use http = new HttpClient(server)
        let engine = Shared.create http Llm.defaults
        return! ShotStep.write engine seen narration last CancellationToken.None
    }

[<Tests>]
let tests =
    testList
        "shot line (#371)"
        [ test "the distance, the act, then each other person by name with what they do" {
              Expect.equal
                  (lineOf draft)
                  { Shot =
                      "A close view of hands or a face: Mira pulls a silver compass out of the wet shingle. "
                      + "Bram bends over her shoulder."
                    Mood = "sudden hope" }
                  "one line"
          }

          test "a pronoun in front of the act gives way to the name, and line breaks go" {
              let line =
                  lineOf
                      { draft with
                          Act = { Who = mira; Does = "She\nruns!" }
                          Others = [ { Who = bram; Does = " " } ] }

              Expect.stringEnds line.Shot ": Mira runs! Bram." "names first"
          }

          test "the answer's word for a distance does not stay in the line" {
              let line =
                  lineOf
                      { draft with
                          Act =
                              { Who = mira
                                Does = "doubles over, WholeBodies." }
                          Others = [ { Who = bram; Does = "CloseUp" } ] }

              Expect.stringEnds line.Shot ": Mira doubles over. Bram." "the act alone"
          }

          test "an id written for a name becomes the name" {
              let line =
                  lineOf
                      { draft with
                          Act =
                              { Who = mira
                                Does = "drifts to bram's side" } }

              Expect.stringContains line.Shot "Mira drifts to Bram's side." "the name"
          }

          test "nobody twice, nobody who is not here, and no line without an act" {
              let line =
                  lineOf
                      { draft with
                          Others =
                              draft.Others @ [ { Who = mira; Does = "waves" }; { Who = lurker.Id; Does = "creeps up" } ] }

              Expect.equal line (lineOf draft) "the same line"

              Expect.isError
                  (shot
                      people
                      { draft with
                          Act = { Who = mira; Does = " " } })
                  "no act"

              Expect.isError
                  (shot
                      people
                      { draft with
                          Act = { Who = lurker.Id; Does = "waits" } })
                  "nobody here"
          }

          test "a stored line tells its distance, and the next page is not offered it" {
              for distance in distances do
                  let line = (lineOf { draft with Distance = distance }).Shot
                  Expect.equal (distanceOf line) (Some distance) "read back"
                  Expect.equal (offered (Some line)) (List.except [ distance ] distances) "the others"
                  let schema = ShotStep.schema people (Some line)
                  Expect.isFalse (schema.Contains $"\"{distance}\"") "barred by the schema"

              Expect.equal (offered (Some "A wide shot: Mira and Bram arrive.")) distances "an older line bars nothing"
              Expect.equal (offered None) distances "nor does the first page"
          }

          testTask "the request holds the page's words and those in sight, and nobody hidden" {
              let server = new Server(HttpStatusCode.OK, Json.serialize draft)
              let seen = PlayersView.worldWith pages [] "Mira digs in the shingle." hidden
              let! (shot: Result<Shot, string>), (_: float) = asked server seen "Mira digs in the shingle." None
              Expect.equal shot (Ok(lineOf draft)) "the line"
              let body = Expect.wantSome (List.tryExactlyOne server.Bodies) "one call"
              Expect.stringContains body "Mira digs in the shingle." "the page"
              Expect.isLessThan (body.IndexOf "[mira] Mira") (body.IndexOf "[bram] Bram") "the party first"
              Expect.isFalse (body.Contains "[tam]") "nor someone in sight whom the page does not name"

              for secret in [ "Grey Lurker"; "grey-lurker"; "lurker-concept" ] do
                  Expect.isFalse (body.Contains secret) $"no '{secret}'"
          }

          testTask "whom the arc made is asked about only once the page names them, and never by their role" {
              let spy =
                  { world.Characters[tam] with
                      Id = CharacterId "pell"
                      Name = "Pell"
                      Concept = "the smugglers' spy"
                      Tags = Set.empty }

              let made =
                  [ { pages.Head with
                        Arced = Some [ CharacterCreated spy ] } ]

              let told = Evolve.ofPages made

              let requestFor narration =
                  task {
                      let server = new Server(HttpStatusCode.OK, Json.serialize draft)
                      let! _ = asked server (PlayersView.worldWith made [] narration told) narration None
                      return Expect.wantSome (List.tryExactlyOne server.Bodies) "one call"
                  }

              let! (unnamed: string) = requestFor "Mira digs in the shingle."
              Expect.isFalse (unnamed.ToLowerInvariant().Contains "pell") "not named yet: not asked about"
              let! (named: string) = requestFor "Pell waves from the pier."
              Expect.stringContains named "[pell] Pell" "named by the page"

              for body in [ unnamed; named ] do
                  Expect.isFalse (body.Contains "spy") "never the role"
          }

          testTask "someone hidden never reaches the line, even if the model names them" {
              let answer =
                  { draft with
                      Others = [ { Who = lurker.Id; Does = "creeps up" } ] }

              let server = new Server(HttpStatusCode.OK, Json.serialize answer)

              let! (shot: Result<Shot, string>), (_: float) =
                  asked server (PlayersView.worldWith pages [] "" hidden) "Mira digs." None

              Expect.isFalse ((Expect.wantOk shot "a line" |> _.Shot).Contains "Lurker") "left out"
          }

          test "a page is asked about the party, the fight and whoever it names" {
              let ids seen narration = ShotStep.people seen narration |> List.map _.Id
              Expect.equal (ids world "Rain falls.") [ mira; bram ] "the party alone"
              Expect.equal (ids world "Tam waves from the pier.") [ mira; bram; tam ] "and Tam, named"
              Expect.equal (ids world "The tams close in.") [ mira; bram; tam ] "and one of several"

              let fight: Combat =
                  { Round = 1
                    Order =
                      [ { Id = tam
                          Side = FoeSide
                          Initiative = 9
                          Zone = None } ]
                    Timers = []
                    StartedOnPage = 1
                    Fled = None
                    Edges = None }

              Expect.equal
                  (ids { world with Combat = Some fight } "The brute swings.")
                  [ mira; bram; tam ]
                  "a foe unnamed"
          }

          testTask "the request says who is who, never who is down, so a page's 'the dwarf' is known" {
              let server = new Server(HttpStatusCode.OK, Json.serialize draft)

              let fallen =
                  { world.Characters[bram] with
                      Visual = "stocky dwarf man"
                      Pronouns = Some Pronouns.He
                      Class = Some "fighter"
                      Life = Down }

              let seen =
                  { world with
                      Characters = world.Characters.Add(bram, fallen) }

              let! _ = asked server seen "The dwarf lies still." None
              let body = Expect.wantSome (List.tryExactlyOne server.Bodies) "one call"
              Expect.stringContains body "[bram] Bram: a man, a dwarf, fighter" "who he is"
              Expect.isFalse (body.Contains "fighter, unconscious") "his state is the page's to tell"
          }

          testTask "an answer that cannot be read is an error after one call, and the page goes on" {
              let server = new Server(HttpStatusCode.OK, "{")
              let! (shot: Result<Shot, string>), (_: float) = asked server world "Mira digs." None
              Expect.isError shot "no line"
              Expect.hasLength server.Bodies 1 "asked once"
          }

          test "someone down is in the picture only when the page speaks of them" {
              let brought life =
                  let fallen =
                      { world.Characters[bram] with
                          Visual = "stocky dwarf man"
                          Pronouns = Some Pronouns.He
                          Class = Some "fighter"
                          Life = life }

                  { world with
                      Characters = world.Characters.Add(bram, fallen) }

              let ids life narration = ShotStep.people (brought life) narration |> List.map _.Id

              for life in [ Down; Dead ] do
                  Expect.equal (ids life "Mira runs for the rope.") [ mira ] "not a word of him"
                  Expect.equal (ids life "Mira bows to the man at the bar.") [ mira ] "that is anyone"
                  Expect.equal (ids life "Mira kneels by Bram.") [ mira; bram ] "by name"
                  Expect.equal (ids life "Mira kneels by the dwarf.") [ mira; bram ] "by his people"
                  Expect.equal (ids life "Mira stands over her fallen companion.") [ mira; bram ] "as someone fallen"
                  Expect.equal (ids life "Mira drags the fighter away.") [ mira; bram ] "by his class"

              let bothDown =
                  let before = brought Down

                  { before with
                      Characters =
                          before.Characters.Add(
                              mira,
                              { before.Characters[mira] with
                                  Life = Down }
                          ) }

              Expect.equal
                  (ShotStep.people bothDown "They tumble down the stairs." |> List.map _.Id)
                  [ mira; bram ]
                  "a page about both"

              Expect.equal (ids Alive "Mira runs for the rope.") [ mira; bram ] "on his feet"
          } ]
