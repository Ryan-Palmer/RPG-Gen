// #249: which copied words make code refuse a line of paid care ("Bram has no wound")? Core only, no model.
// Build src/RPGGen.Eval first, then: dotnet fsi spikes/care-finds-249/objects.fsx
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open RPGGen.Core
open RPGGen.Eval

let lines =
    [ "ex-hall", "bram", "Bram sits by the hearth and pays Sister Maud two silver to clean and dress his wound.", "wound"
      "ex-hall", "bram", "Bram asks Sister Maud to see to his gash.", "gash"
      "ex-hall", "bram", "Bram shows Sister Maud his cut.", "cut"
      "ex-hall", "bram", "Bram asks Sister Maud to look at his injury.", "injury"
      "ex-hall", "bram", "Bram has Sister Maud clean his wounds.", "wounds"
      "ex-hall", "bram", "Bram asks Sister Maud to rub salve on his bruises.", "bruises"
      "ex-hall", "bram", "Bram asks Sister Maud to change his bandage.", "bandage"
      "ex-market", "fenn", "Fenn pays Brother Anselm to bind his cut hand.", "cut hand" ]

for fixture, who, line, words in lines do
    let world = ExploitFixtures.world fixture
    printfn "%-10s %A" words (Objects.check world world.Characters[CharacterId who] line (Some words))
