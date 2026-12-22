// #262 offline: what today's code checks do with the three plans, given the actions a good Interpreter would write.
// Greyhollow gate (Pip holds a bow, a hostile goblin is here), with a lamp told at the table (a fact, no item), and
// with a lamp item lying here. No model. Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/chained-262/today.fsx
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let gate = Fixtures.world "greyhollow-gate"
let told = Evolve.fold gate [ FactSet("lamps-by-the-fire", "two oil lamps stand by the fire") ]

let lying =
    let item =
        { (Seq.head gate.Items.Values) with
            Id = ItemId "oil-lamp"
            Name = "Oil Lamp"
            Kind = ItemKind.Gear
            Holder = InLocation gate.PartyLocation
            Tags = Set.empty }

    Evolve.fold gate [ ItemCreated item ]

let pip, goblin = CharacterId "pip", CharacterId "goblin-lookout"

let bow =
    gate.Items.Values
    |> Seq.tryFind (fun item -> item.Holder = HeldBy pip && item.Name.Contains "bow")
    |> Option.map _.Id

let act intent kind : PlannedAction =
    { Actor = pip
      Intent = intent
      Kind = kind }

let check skill = Check("", SkillCheck skill, Medium, Normal, None)

let show title world input actions copied =
    let view = Interpret.view world []
    printfn "\n== %s: %s\n   the slice tells of a lamp: %b" title input (view.Slice.ToLower().Contains "lamp")

    for action in Interpret.answerChecks world view input actions do
        let settled =
            AttackChoice.settle
                world
                action
                AttackChoice.Nobody
                (bow |> Option.map Id.item |> Option.defaultValue "UNARMED")

        let objects = Objects.checkAction world world.Characters[pip] input settled copied

        printfn
            "   %s\n     after answerChecks: %A\n     attack question NOBODY: %A\n     object check: %A"
            action.Intent
            action.Kind
            settled.Kind
            objects

let throwAndShoot =
    [ act "throws the lamp over the goblin's head" (check Athletics)
      act "shoots the lamp with a fire arrow" (Attack(goblin, bow)) ]

for name, world in [ "fact only", told; "item here", lying; "neither", gate ] do
    show
        name
        world
        "Pip throws an oil lamp over the goblin's head, then shoots it with a fire arrow."
        throwAndShoot
        (Some "oil lamp")

    show
        name
        world
        "Pip throws his oil lamp over the goblin's head, then shoots the lamp with a fire arrow."
        throwAndShoot
        (Some "his oil lamp")

    show
        name
        world
        "Pip looks for a lamp by the fire and throws it at the straw."
        [ act "looks for a lamp by the fire" (check Perception)
          act "throws the lamp at the straw" (check Athletics) ]
        (Some "a lamp")
