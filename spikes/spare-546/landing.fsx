// #546: the ids whose dice let Hilde's hammer fell Cob on the first page of the scene `one-left`, both as the player's words alone would have it (Pip
// repeats his last shot) and once the question has spared Cob. So the lines of evals/mechanics/spares.json always meet the question. No model.
//   dotnet fsi spikes/spare-546/landing.fsx
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let scene = MechanicsScenes.scene "one-left"
let world = Evolve.ofPages [ scene.Page ]
let hilde, cob = CharacterId "hilde", CharacterId "cob"
let hammer = World.itemsHeldBy hilde world |> List.find (fun item -> item.Kind = Weapon "warhammer") |> _.Id
let blow: PlannedAction = { Actor = hilde; Intent = "Hilde strikes Cob"; Kind = Attack(cob, Some hammer) }

let play id repeat answers =
    let header = ExploitFixtures.header scene id repeat
    Combat.playRoundAnswered None [] answers None header.Seed 1 world [] scene.Page.Actions [ blow ]

let lands id repeat =
    match play id repeat RulingAnswers.none with
    | Some first when first.Outcome.Felled |> List.exists (fun (_, foe) -> foe = cob) ->
        let wish = RulingAnswers.none.Add((hilde, blow.Intent), SpareAnswer [ cob ])
        play id repeat wish |> Option.exists (fun again -> Spare.isKnockedOut again.Outcome.World cob)
    | _ -> false

for number in 1..40 do
    let id = $"spare-p%02d{number}"
    let by = play id 1 RulingAnswers.none |> Option.map (fun first -> first.Outcome.Felled |> List.map (fun (order, _) -> Id.character order.Actor))
    if lands id 1 && lands id 2 then printfn "%s felled by %A" id by
