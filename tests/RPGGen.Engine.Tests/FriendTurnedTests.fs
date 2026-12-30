/// The story's own friend whom an answer makes again as an enemy (#591, docs/design/told-wrong.md), with a fake server: the
/// question is asked on a page that is not calm, and a clear NOT brings them as they were.
module RPGGen.Engine.Tests.FriendTurnedTests

open System.Net.Http
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private tam = CharacterId "old-tam"

/// Old Tam is the arc's own, Indifferent, one way off.
let private world =
    let made, _, _ =
        Decide.applyOps
            (ResolveTests.context ())
            (ResolveTests.withTam false)
            [ CreateLocation
                  { Name = "The Jetty"
                    Description = "A rotting jetty."
                    Visual = "a jetty"
                    ConnectTo = Some(Place "here")
                    WayThere = "the shore path"
                    WayBack = "the shore path"
                    PartyEntersNow = false } ]

    let away = LocationId "the-jetty"

    let arc = BriefTests.arcOf made

    { made with
        Arc =
            Some
                { arc with
                    Cast =
                        arc.Cast
                        |> List.map (fun entry ->
                            { entry with
                                Bound = Some(EntityRef.Character tam, 1) }) }
        Characters =
            made.Characters.Add(
                tam,
                { made.Characters[tam] with
                    Location = away
                    Attitude = Indifferent }
            ) }

let private sneaks: PlannedAction list =
    [ { Actor = CharacterId "mira"
        Intent = "Mira slips behind the thugs."
        Kind = Check("sneaks", SkillCheck Stealth, Medium, Normal, None) } ]

let private hostile =
    CreateCharacter
        { Name = "Old Tam"
          Pronouns = None
          Concept = "commoner"
          Visual = "a soaked old man"
          Description = ""
          StatBlock = Some "commoner"
          Attitude = Hostile
          Place = Place "here"
          Carrying = [] }

/// What becomes of Old Tam, and how often the question changed the answer.
let private turned word =
    task {
        let engine = Shared.create (new HttpClient(new CareStepTests.Server(word, true))) Llm.defaults

        let! (settled: Resolution), _, _, (calls: Llm.CallRecord list) =
            Settle.settle engine world [] None sneaks "" (ResolveTests.answer [ hostile ]) CancellationToken.None

        let after, _, rejected = Decide.applyOps (ResolveTests.context ()) world settled.Ops
        Expect.isEmpty rejected "he comes"
        Expect.equal after.Characters.Count world.Characters.Count "nobody new"
        Expect.equal after.Characters[tam].Location world.PartyLocation "to the party"

        return
            after.Characters[tam].Attitude,
            calls |> List.filter (fun call -> call.Agent = "hostiledemoted") |> List.length
    }

[<Tests>]
let tests =
    testList
        "the story's own friend made an enemy (#591)"
        [ testTask "a clear NOT: he comes as he was" {
              let! (found: Attitude * int) = turned "NOT"
              Expect.equal found (Indifferent, 1) "no enemy"
          }

          testTask "ENEMY: he turns on the party, as the answer said" {
              let! (found: Attitude * int) = turned "ENEMY"
              Expect.equal found (Hostile, 0) "an enemy"
          } ]
