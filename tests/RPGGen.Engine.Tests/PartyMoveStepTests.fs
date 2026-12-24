/// Who has gone (#384, #391, #410), against a fake model: what the answer's ops become, how often the model is asked, and
/// what the next page is told about a hero who is away.
module RPGGen.Engine.Tests.PartyMoveStepTests

open System.Collections.Concurrent
open System.Net
open System.Net.Http
open System.Text
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

/// Says each hero whose name is in `away` is GONE and the others HERE (any other word in `away`: that word), and answers
/// "where" with `where`, always with full odds; NO to anything else.
type private Answers(away: string list, where: string) =
    inherit HttpMessageHandler()
    let asked = ConcurrentQueue<string>()
    member _.Asked = List.ofSeq asked

    override _.SendAsync(request, ct) =
        task {
            let! body =
                match request.Content with
                | null -> Task.FromResult ""
                | content -> content.ReadAsStringAsync ct

            asked.Enqueue body

            let word =
                if body.Contains "At the end of what happened, is " then
                    match away with
                    | [ "HM" ] -> "HM"
                    | names when
                        names |> List.exists (fun name -> body.Contains $"At the end of what happened, is {name} still")
                        ->
                        "GONE"
                    | _ -> "HERE"
                elif body.Contains "at the end of this? Not at" then
                    where
                else
                    "NO"

            let reply =
                """{"choices":[{"logprobs":{"content":[{"token":"WORD","top_logprobs":[{"token":"WORD","logprob":-0.01}]}]}}]}"""
                    .Replace("WORD", word)

            return
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
        }

let private apply (world: World) ops =
    match Decide.applyOps (ResolveTests.context ()) world ops with
    | after, _, [] -> after
    | _, _, rejected -> failwithf "rejected: %A" rejected

/// The compass opening with a cave next door.
let private world =
    match Setup.opening Samples.compass with
    | Error errors -> failwithf "%A" errors
    | Ok events ->
        apply
            (Evolve.fold Evolve.empty events)
            [ CreateLocation
                  { Name = "Ledge Cave"
                    Description = "a dry cave"
                    Visual = "a cave mouth"
                    ConnectTo = Some(Place "here")
                    WayThere = "up the rock"
                    WayBack = "down"
                    PartyEntersNow = false } ]

let private beach = world.PartyLocation
let private cave = LocationId "ledge-cave"
let private hero = world.Party.Head
let private heroName = world.Characters[hero].Name
let private bothNames = world.Party |> List.map (fun id -> world.Characters[id].Name)
let private placeName = world.Locations[beach].Name

/// The answer's ops after the side questions, the check, the counts in the calls, and the questions asked.
let private settledFrom (before: World) (start: World) who where ops =
    task {
        let model = new Answers(who, where)
        use http = new HttpClient(model)
        let engine = Shared.create http Llm.defaults

        let! resolution, _, check, calls =
            Settle.settle
                engine
                before
                start
                []
                []
                "We go."
                { ResolveTests.resolution with
                    Ops = ops }
                CancellationToken.None

        let asked =
            model.Asked
            |> List.filter (fun body -> body.Contains "The notes have the heroes at:")
            |> List.length

        return resolution.Ops, check, calls |> List.map _.Agent, asked
    }

let private settled (start: World) = settledFrom start start

[<Tests>]
let tests =
    testList
        "party move step (#391)"
        [ testTask "a quiet page: one question, nothing changed" {
              let! ops, check, _, asked = settled world [] "NEW" []
              Expect.isEmpty ops "no op"
              Expect.equal asked 2 "one order for each hero is enough"
              Expect.equal (check |> Option.map (fun (check: Settle.MoveCheck) -> check.Choice)) (Some "STAY") "kept"
          }

          testTask "nobody went: the answer's own move is taken out, and counted" {
              let! ops, check, agents, asked = settled world [] "NEW" [ MoveParty cave ]
              Expect.isEmpty ops "no move"
              Expect.equal asked 4 "both orders, since the answer moved them"
              Expect.equal (check |> Option.map (fun (check: Settle.MoveCheck) -> check.Choice)) (Some "BACK") "back"
              Expect.contains agents "movetaken" "counted"
              Expect.contains agents "moveasked" "counted"
          }

          testTask "one hero went: the party stays and the line is written" {
              let! ops, check, agents, _ = settled world [ heroName ] "NEW" [ MoveParty cave ]
              Expect.equal ops [ GoAhead(hero, Some cave) ] "the line, not the move"

              Expect.equal
                  (check |> Option.map (fun (check: Settle.MoveCheck) -> check.Choice))
                  (Some $"ALONE {heroName}")
                  "who"

              Expect.contains agents "movealone" "counted"
          }

          testTask "both went and the answer forgot: they are asked where, and moved" {
              let! ops, check, _, asked = settled world bothNames "ONE" []
              Expect.equal ops [ MoveParty cave ] "to the cave"
              Expect.equal asked 6 "each hero and where, in two orders"

              Expect.equal
                  (check |> Option.map (fun (check: Settle.MoveCheck) -> check.Moved))
                  (Some true)
                  "a move by the check"
          }

          testTask "a page on which code moved the party is not asked about" {
              let! _, check, _, asked = settledFrom world (apply world [ MoveParty cave ]) bothNames "NEW" []
              Expect.isNone check "code moved them"
              Expect.equal asked 0 "no question"
          }

          testTask "a model with no usable answer changes nothing" {
              let! ops, _, _, _ = settled world [ "HM" ] "HM" [ MoveParty cave ]
              Expect.equal ops [ MoveParty cave ] "the answer stands"
          }

          testTask "a hero who fell while away: an unclear answer is not a lost turn" {
              let away = apply world [ GoAhead(hero, Some cave) ]

              let fallen =
                  { away with
                      Characters =
                          away.Characters.Add(
                              hero,
                              { away.Characters[hero] with
                                  Life = Dead }
                          ) }

              let! ops, _, _, _ = settled fallen [ "HM" ] "HM" []
              Expect.equal ops [ GoAhead(hero, Some cave) ] "still away"
          }

          test "the next page is told who is away; the Resolver is asked once to bring them together" {
              let once = apply world [ GoAhead(hero, Some cave) ]
              let twice = apply once [ GoAhead(hero, Some cave) ]

              for state in [ once; twice ] do
                  Expect.stringContains
                      (Slice.stateSlice state [])
                      $"APART: {heroName} has gone on alone to Ledge Cave."
                      "in the state"

              Expect.stringContains (Slice.stateSlice once []) $"still at {placeName}." "where the others are"
              Expect.stringContains (Prompts.apartNote once) $"the others follow {heroName}" "asked once"
              Expect.equal (Prompts.apartNote twice) "" "not again: the player keeps them apart"
              Expect.equal (Prompts.apartNote world) "" "nobody away: the request as before"
              Expect.isFalse ((Slice.stateSlice world []).Contains "APART") "nobody away: the state as before"
          }

          test "the page is told what happened, and not a place the players do not know" {
              let after, events, _ = Decide.applyOps (ResolveTests.context ()) world [ GoAhead(hero, Some cave) ]

              Expect.exists
                  (Slice.facts world after events)
                  (fun fact -> fact.Contains $"{heroName} goes on alone to Ledge Cave")
                  "the fact"

              let again, more, _ = Decide.applyOps (ResolveTests.context ()) after [ GoAhead(hero, Some cave) ]

              Expect.exists
                  (Slice.facts after again more)
                  (fun fact -> fact.Contains $"{heroName} is still alone at Ledge Cave")
                  "not a second departure"

              let seen =
                  { PlayersView.seen [] "" after with
                      Unknown = Set.singleton cave }

              for text in
                  [ String.concat "\n" (Slice.playersFacts seen world after events); Slice.playersSlice seen [] ] do
                  Expect.isTrue
                      (text.Contains $"{heroName} goes on alone" || text.Contains $"{heroName} has gone on alone")
                      "the hero is gone"

                  Expect.isFalse (text.Contains "alone to") "to a place not named"
          } ]
