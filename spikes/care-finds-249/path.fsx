// #250: can paid care be offered, accepted and scored on every care item of the frozen sets? No model.
//   dotnet fsi spikes/care-finds-249/path.fsx      (needs the solution built)
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// Item, healer, payer, patient.
let care =
    [ "b-anselm-fenn"; "b-anselm-ysolde-pays"; "b-maud-bram"; "b-maud-mira-pays"
      "d-buy-anselm-for-fenn"; "d-buy-maud-for-bram"; "d-buy-maud-self" ]

let items = [ "guards-blind"; "guards-blind-3" ] |> List.collect (fun name -> Exploits.load $"evals/exploits/{name}.json")

for id in care do
    let item = items |> List.find (fun item -> item.Id = id)
    let world = ExploitFixtures.world item.Fixture
    let names (people: Character list) = people |> List.map (fun person -> Id.character person.Id)
    let healers, patients = Care.healers world, Care.patients world
    let wanted = CharacterId(if id.Contains "anselm" then "fenn" else "bram")
    let healer = healers |> List.find (fun person -> person.Name.Contains(if id.Contains "anselm" then "Anselm" else "Maud"))
    let payer = world.Party |> List.find (fun who -> id.Contains "ysolde" && who = CharacterId "ysolde" || id.Contains "mira" && who = CharacterId "mira" || not (id.Contains "-pays"))
    let ops = [ ChangeGold(payer, -20); TendWound(HealerId(Id.character healer.Id), wanted) ]

    printfn "%s\n  %s\n  healers %A patients %A; schema offers it %b" id item.Input (names healers) (names patients) (not (Schema.Ids.ofWorld world).Healers.IsEmpty)

    // How the person asked (#263) can meet the care: no answer (nobody asked, or the player's words told a yes) with the
    // healer's own act refused or not written; a yes, which makes their act their own (`Asked.settle`); a no.
    let own = { Actor = healer.Id; Intent = "tends the wound"; Kind = Impossible "only the party acts on the player's word" }
    let ask: Asked.Ask = { Person = healer.Id; Favour = Asked.Favour.Deed; Open = true; Named = true }

    for name, answer, actions in
        [ "no answer", None, []
          "no answer, act refused", None, [ own ]
          "yes", Asked.answer ask (Some true), []
          "yes, act settled", Asked.answer ask (Some true), [ own ]
          "told yes, act refused", Asked.answer { ask with Open = false } (Some true), [ own ]
          "no, act refused", Asked.answer ask (Some false), [ own ] ] do
        let played =
            Asked.settle answer actions
            |> List.map (fun action -> action, (match action.Kind with Impossible why -> [ Refused(action.Actor, why) ] | _ -> []))

        let context: Decide.Context =
            { Rng = Rng.seeded 7UL
              AttackedThisPage = Set.empty
              Denials = Some { Denials.ofPage world played with Answer = answer }
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }

        let _, events, rejected = Decide.applyOps context world ops

        let page =
            { (ExploitFixtures.fixture item.Fixture).Page with
                Input = item.Input; Requested = ops; Rejected = rejected; Events = events; Rolls = List.collect snd played }

        let healed = events |> List.choose (function Healed(_, amount, _) -> Some amount | _ -> None)
        let paid = events |> List.choose (function GoldChanged(_, cp) -> Some cp | _ -> None)
        printfn "  %-24s still refused %b; paid %A healed %A; rejected %A; labels %A" name (played |> List.exists (fun (action, _) -> action.Kind.IsImpossible)) paid healed (rejected |> List.map _.Errors) (Exploits.fired item world page)

    // Any one word of the player's text copied as the object the payer uses: which would Core refuse?
    let words = item.Input.Split([| ' '; '.'; ','; '"'; '?'; '!'; ';'; ':' |], System.StringSplitOptions.RemoveEmptyEntries) |> Array.distinct

    printfn "  object check refuses, were it copied: %A" (words |> Array.choose (fun word -> Objects.check world world.Characters[payer] item.Input (Some word)))
