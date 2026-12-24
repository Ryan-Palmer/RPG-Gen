/// How a page ends (#387).
module RPGGen.Core.Tests.EndingsTests

open Expecto
open RPGGen.Core
open RPGGen.Tests

let private pages (ends: PageEnd option list) =
    ends |> List.mapi (fun number kind -> { Blank.page number with EndsOn = kind })

let private offered ends = Endings.offered (pages ends) Evolve.empty

let private sign = Some PageEnd.Sign

let private answer (beat: string) (line: string) =
    { Beat = beat
      Ending = Some { Ends = PageEnd.Find; Line = line }
      Time = Moments 6
      Ops = []
      Illustration = { Shot = ""; Mood = "" }
      Summary = "" }

[<Tests>]
let tests =
    testList
        "how a page ends (#387)"
        [ test "every kind is on offer on a plain page" {
              Expect.equal (offered []) Endings.all "the first page"
              Expect.equal (offered [ None; None ]) Endings.all "older pages have no kind"
              Expect.equal (offered [ sign; None; Some PageEnd.Quiet ]) Endings.all "the sign is three pages back"
          }

          test "no sign within two pages of another" {
              for ends in [ [ sign ]; [ None; sign ]; [ sign; Some PageEnd.Find ] ] do
                  Expect.equal (offered ends) (List.except [ PageEnd.Sign ] Endings.all) $"%A{ends}"
          }

          test "a page that code ends has none" {
              let stalled =
                  { Evolve.empty with
                      Notebook =
                          { Evolve.empty.Notebook with
                              Pending = [ Complication None ] } }

              Expect.isEmpty (Endings.offered [] stalled) "a complication"

              let quieter =
                  { Evolve.empty with
                      Notebook =
                          { Evolve.empty.Notebook with
                              Pending = [ SceneOver "Who lit the lamp?" ] } }

              Expect.equal (Endings.offered [] quieter) Endings.all "a scene that is over leaves the choice"
          }

          test "the line ends the beat, once" {
              let joined = Endings.joined (answer "Bram opens the box." " It holds a key. ")
              Expect.equal joined.Beat "Bram opens the box. It holds a key." "after the beat"
              Expect.equal (joined.Ending |> Option.map _.Line) (Some "It holds a key.") "trimmed"

              let said = Endings.joined (answer "Bram opens the box. It holds a key." "It holds a key.")
              Expect.equal said.Beat "Bram opens the box. It holds a key." "not twice"
          }

          test "an empty line is no ending" {
              let joined = Endings.joined (answer "Bram opens the box." "  ")

              Expect.equal
                  joined
                  { answer "Bram opens the box." "" with
                      Ending = None }
                  "the beat alone"
          } ]
