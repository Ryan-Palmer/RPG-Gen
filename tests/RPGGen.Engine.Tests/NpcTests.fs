/// #253 (docs/design/npc-agents.md): the addressed person's line reaches the page word for word, its schema offers
/// only its own things, and its memory is the pages it was present for.
module RPGGen.Engine.Tests.NpcTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

/// The deltas through the replacer, then the end of the stream: the shown text and how many marks were placed.
let private streamed (says: string) (deltas: string list) =
    let shown, state =
        deltas
        |> List.fold
            (fun (shown: string list, state) delta ->
                let text, state = Npc.feed says state delta
                text :: shown, state)
            ([], Npc.placing)

    String.concat "" (List.rev shown) + Npc.finish state, state.Placed

[<Tests>]
let tests =
    testList
        "the addressed person speaks (#253)"
        [ test "the mark is replaced by the quoted line, split across deltas or not" {
              let whole, placed = streamed "Not today." [ "Tam spits. <<LINE>> He turns away." ]
              Expect.equal whole "Tam spits. “Not today.” He turns away." "whole mark"
              Expect.equal placed 1 "placed once"

              let split, _ = streamed "Not today." [ "Tam spits. <"; "<LI"; "NE"; ">> He turns away." ]
              Expect.equal split whole "split mark"
          }

          test "no mark reaches the reader: a second is dropped, an unfinished one is shown as written" {
              let twice, placed = streamed "No." [ "<<LINE>> and <<LINE>>." ]
              Expect.equal twice "“No.” and ." "the second mark dropped"
              Expect.equal placed 2 "both counted"
              let unfinished, none = streamed "No." [ "A sigh <<LI" ]
              Expect.equal unfinished "A sigh <<LI" "held text shown at the end"
              Expect.equal none 0 "nothing placed"
          }

          test "without the mark the line is kept if written, else put after the first paragraph" {
              let written, fell = Npc.settle "Old Tam" "Not today." 0 "Tam spits. \"Not today,\" he says."
              Expect.isFalse fell "already there word for word"
              Expect.equal written "Tam spits. \"Not today,\" he says." "unchanged"

              let placed, fellBack = Npc.settle "Old Tam" "Not today." 0 "Tam spits.\n\nThe tide turns."
              Expect.isTrue fellBack "fell back"

              Expect.equal
                  placed
                  "Tam spits.\n\nOld Tam says, “Not today.”\n\nThe tide turns."
                  "after the first paragraph"
          }

          test "an offer is the op it stands for" {
              let world = Evolve.empty

              Expect.equal
                  (Npc.offerOp world (CharacterId "old-tam") (Npc.GiveItem(ItemId "fishing-knife", MemberId "mira")))
                  (TransferItem(ItemId "fishing-knife", Destination "mira"))
                  "a gift"

              Expect.equal
                  (Npc.offerOp world (CharacterId "old-tam") (Npc.Promise(500, None, "the compass")))
                  (PromiseReward(CharacterId "old-tam", 500, None, "the compass"))
                  "a promise"
          }

          test "the speaker's schema offers the people here and nobody" {
              let schema = Schema.speakerReply [ "old-tam"; "corvo" ] NpcPrompts.nobody
              Expect.stringContains schema "\"enum\":[\"old-tam\",\"corvo\",\"nobody\"]" "ids then nobody"
          } ]

/// The compass party with Old Tam (a knife), a quiet onlooker (nothing held), Warden Brannoch (a promise still owed) and
/// a wolf.
let private beach =
    let ctx: Decide.Context =
        { Rng = Rng.fixedRolls [ 4 ]
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let person name statBlock carrying =
        CreateCharacter
            { Name = name
              Concept = $"{name}, who wants the party gone"
              Visual = name
              Description = ""
              StatBlock = statBlock
              Attitude = Indifferent
              Place = Place "here"
              Carrying = carrying }

    let opened =
        match Setup.opening Samples.compass with
        | Ok events -> Evolve.fold Evolve.empty events
        | Error errors -> failwithf "%A" errors

    let built, _, rejected =
        Decide.applyOps
            ctx
            opened
            [ person "Old Tam" (Some "commoner") [ "Fishing Knife" ]
              person "Onlooker" (Some "commoner") []
              person "Warden Brannoch" (Some "guard") []
              person "Wolf" (Some "wolf") []
              PromiseReward(CharacterId "warden-brannoch", 500, None, "for clearing the shore") ]

    if not rejected.IsEmpty then
        failwithf "rejected: %A" rejected

    built

let private schemaTests =
    testList
        "the addressed person's own schema and answers (#253)"
        [ test "each person's schema offers only its own things" {
              let schemaOf id = Npc.schemaFor beach beach.Characters[CharacterId id]
              let tam = schemaOf "old-tam"
              Expect.stringContains tam "GiveItem" "Tam can give"
              Expect.stringContains tam "fishing-knife" "his knife"
              Expect.isFalse (tam.Contains "PayPromise") "Tam owes nothing"
              Expect.isFalse (tam.Contains "chain-shirt") "not the warden's gear"
              Expect.stringContains (schemaOf "onlooker") "Promise" "anyone can promise"
              Expect.stringContains (schemaOf "warden-brannoch") "PayPromise" "the warden owes"
          }

          test "answers read: no offer, a gift, a promise" {
              let read (text: string) = Expect.wantOk (Json.deserialize<Npc.NpcReply> text) "reads"

              let refused = read """{"Stance":"Refuse","Offer":null,"Says":"No."}"""
              Expect.equal refused.Stance Stance.Refuse "refuse"
              Expect.isNone refused.Offer "no offer"

              let given =
                  read
                      """{"Stance":"Agree","Offer":{"GiveItem":{"item":"fishing-knife","toward":"mira"}},"Says":"Take it."}"""

              Expect.equal given.Offer (Some(Npc.GiveItem(ItemId "fishing-knife", MemberId "mira"))) "gift"

              let promised =
                  read
                      """{"Stance":"Bargain","Offer":{"Promise":{"cp":500,"item":null,"reason":"the compass"}},"Says":"Find it first."}"""

              Expect.equal promised.Offer (Some(Npc.Promise(500, None, "the compass"))) "promise"
          }

          test "a beast is never spoken to; the people are" {
              let names = Npc.candidates beach |> List.map _.Name
              Expect.containsAll names [ "Old Tam"; "Onlooker"; "Warden Brannoch" ] "people"
              Expect.isFalse (List.contains "Wolf" names) "no wolf"
          }

          test "the person's request has no empty wants and hides nothing it was not given" {
              let tam = beach.Characters[CharacterId "old-tam"]
              let view = Npc.view beach [] tam
              let request = NpcPrompts.npcUser beach view "Mira asks Old Tam for his knife." [] ""
              Expect.isFalse (request.Contains "WHAT YOU WANT") "no agenda, no section"
              Expect.isFalse (request.Contains "WHAT YOU HIDE") "no arc role, no section"
              Expect.stringContains request "Old Tam, who wants the party gone" "the concept carries the aim"
          } ]

[<Tests>]
let npcSchemaTests = schemaTests
