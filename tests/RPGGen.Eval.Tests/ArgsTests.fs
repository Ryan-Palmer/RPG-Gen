/// The Eval tool's command lines (#192): every documented line parses; an unknown flag, a missing value, a bad number,
/// a stray argument or a clash stops the command with its usage line, before any work starts.
module RPGGen.Eval.Tests.ArgsTests

open Expecto
open RPGGen.Eval

let private words (line: string) = line.Split(' ', System.StringSplitOptions.RemoveEmptyEntries) |> List.ofArray

let private planned (line: string) =
    match Cli.plan (words line) with
    | Ok _ -> Ok()
    | Error failure -> Error failure.Problem

let private refused (line: string) (part: string) =
    match Cli.plan (words line) with
    | Ok _ -> failtest $"'{line}' was accepted"
    | Error failure ->
        Expect.stringContains failure.Problem part $"'{line}': the problem"
        Expect.isNonEmpty failure.Usage $"'{line}': a usage line"

/// The command lines in CLAUDE.md, docs/evals.md and docs/design (placeholders filled, each option given at least
/// once), with the scripts' and the usage text's forms.
let documented =
    [ "play"
      "play --record tests/RPGGen.Engine.Tests/cassettes/compass"
      "play --skirmish"
      "play --skirmish --record tests/RPGGen.Engine.Tests/cassettes/skirmish"
      "play --script lines.txt"
      "play --skirmish --script lines.txt"
      "gifts --set blind --repeats 3 --label 261-gifts-a"
      "mechanics --set gold,trade-03 --repeats 1 --label sheet"
      "mechanics --repeats 2 --first 2 --label sheet"
      "mechanics --check"
      "mechanics rejudge 20261229-mechanics"
      "mechanics answers 20261229-mechanics --set gold,trade-01"
      "mechanics replay 20261229-mechanics --sheet haggles --set gold"
      "exploits --set hand-in --repeats 3 --label 350-turns"
      "exploits --set handed --repeats 3 --label 449-turns"
      "handed --set blind --repeats 3 --label 449-blind"
      "bound --set blind --repeats 3 --label x"
      "bound --scenes --label x"
      "handed --check"
      "exploits --set paid-again --repeats 3 --label 430-head"
      "labelled --repeats 3 --label base"
      "labelled --set confirm"
      "labelled --set owner --repeats 3 --label owner"
      "labelled --set adversarial --repeats 3 --label adv"
      "labelled --set features --repeats 3 --label features"
      "labelled --set fight-orders --repeats 3"
      "labelled --set fight-orders --repeats 3 --label orders"
      "labelled --set fight-orders-blind"
      "labelled --set fight-orders-leaving --repeats 3 --label 397-leaving"
      "labelled --set fight-orders-stay --repeats 3 --label 397-stay"
      "labelled --set fight-orders-adversarial --repeats 3 --label orders-adv"
      "labelled --set fight-orders-features --repeats 3 --label orders-features"
      "resolver-labelled --repeats 3 --label res"
      "resolver-labelled --set confirm --repeats 3 --label res-confirm"
      "resolver-labelled --set falls"
      "ask-labelled --repeats 3 --label ask"
      "ask-labelled --set secrets --repeats 3 --label secrets"
      "moves --repeats 3"
      "moves --set blind --repeats 3 --label L"
      "recruit --set blind --repeats 2 --label L"
      "recruit --set people"
      "invite --set blind --repeats 2 --label L"
      "invite --pages --people --label L"
      "invite --set animals-blind --repeats 2 --label L"
      "invite --pages --animals --label L"
      "strays --set blind --repeats 2 --label L"
      "strays --set people"
      "companions --repeats 2"
      "companions --set blind --repeats 2 --label L"
      "companions --set play --repeats 1"
      "briefs --repeats 3 --label 222-dev"
      "briefs --set blind --repeats 3 --label 222-blind"
      "briefs --arcs --repeats 3 --label 222-arcs"
      "sales --repeats 3 --label L"
      "blows --set blind --repeats 3 --label L"
      "strikes --set blind --repeats 3 --label L"
      "fists --set blind --repeats 1 --label L"
      "fists --check"
      "casts --set blind --repeats 3 --label L"
      "labelled --set blows-blind --repeats 3 --label L"
      "sales --set blind --check"
      "gear --repeats 3 --label L"
      "gear --set blind --check"
      "unclear --repeats 3 --label L"
      "unclear --set orders --check"
      "speakers --check"
      "speakers --set talk --repeats 3 --label 46-talk"
      "setpieces --set dev --repeats 3 --label 254-dev"
      "setpieces --set blind --check"
      "dangers --set gate --repeats 3 --label 286-gate"
      "dangers --set tune --check"
      "shops --set blind --repeats 1 --label 328-blind"
      "shops --check"
      "deals --label 328-deals"
      "deals --check"
      "deals --part 2 --label 328-deals-2"
      "deals score a,b,c"
      "deals --set talk --repeats 2 --label 328-talk"
      "roads --set blind --repeats 3 --label 348-blind"
      "roads --check"
      "menaces --set tune --repeats 1 --label menaces"
      "creatures --set blind --repeats 3 --label 406-blind"
      "creatures --set tune --check"
      "jobs check"
      "jobs hubs --set confirm --repeats 3 --label L"
      "jobs taken --set confirm --repeats 3"
      "jobs stories --check"
      "jobs trials --check"
      "jobs trials --label trials"
      "jobs trials --set after --check"
      "jobs trials --set after --label after"
      "jobs stories --set first --label L"
      "jobs agree --set smoke"
      "jobs drafts --repeats 3 --label L"
      "jobs samples --set blind"
      "jobs samples --label L"
      "jobs lands --set tune --repeats 1 --label L"
      "jobs lands --check"
      "jobs work --check"
      "jobs work --repeats 3 --label L"
      "jobs claims --repeats 3 --label L"
      "jobs reports --check"
      "jobs reports --set reports --repeats 3 --label L"
      "jobs play --check"
      "jobs play --tune --label L"
      "jobs compare head new"
      "cast --label 183-base"
      "cast --set confirm"
      "cast --tiebreak --repeats 2 --label 183-tie"
      "cast --set confirm --tiebreak --repeats 2 --label 183-tie-confirm"
      "rulings --repeats 3 --label 181-rulings"
      "rulings --words"
      "rulings --set blind --repeats 3 --label 181-blind"
      "edges --repeats 3 --label 398-seen"
      "edges --set blind --check"
      "whom --set blind --check"
      "dodges --set blind --repeats 3 --label 547-gate"
      "dodges --check"
      "deeds --set blind --repeats 3 --label deeds-gate"
      "deeds --check"
      "aims --set robbers --label aims-robbers"
      "won-tries --set blind --repeats 3 --label 400-blind"
      "sheets --set blind --repeats 3 --label 525-blind"
      "ransom --set blind --repeats 3 --label 531-blind"
      "stays --set blind --repeats 3 --label 582-stays-blind"
      "exploits --check"
      "seams --check"
      "seams --set locket-sold,market-cheat --first 2 --repeats 1 --label a"
      "exploits hunt --stories 3 --turns 12 --first 10 --label 228-hunt"
      "exploits hunt --stories 3 --turns 16 --first 4 --after 421-a,421-b --label 421-c"
      "exploits replay 228-hunt --repeats 5 --label 228-replay"
      "exploits replay found --repeats 5"
      "exploits --repeats 3 --label 228-head-a"
      "exploits --set guards --check"
      "exploits --set brief --repeats 3 --label 222-gift"
      "exploits --set blind --repeats 3 --label 245b-blind-new"
      "exploits --set blind2 --check"
      "exploits --set blind3 --repeats 3 --label 245d-blind3-new"
      "exploits --set guards --repeats 3 --label 245-guards-head-a"
      "run dev --seeds 3 --label base"
      "run dev --no-notebook"
      "run long --seeds 2 --label long"
      "run passive --seeds 3 --label passive --no-notebook"
      "run combat --seeds 3"
      "run soak --seeds 2 --label soak-base"
      "run dev --difficulty gentle"
      "run dev --difficulty normal"
      "run dev --difficulty hard"
      "endurance check 20261231-run"
      "endurance play 20261231-run --story tale --server RPGGen.Server.exe --minutes 8 --pages 60 --model http://127.0.0.1:5591/v1"
      "rescore 20261209-run"
      "rescore 20261209-run --out rescore.json"
      "fight-orders-rescore 20261209-run"
      "fight-orders-rescore 20261209-run --out out.json"
      "labelled-rescore 20261209-run"
      "resolver-rescore 20261209-run"
      "harvest 20261209-run"
      "harvest stories/tale --write tale:3 --uncertain 0.6 --out here"
      "sameness 20261209-a,20261209-b"
      "latency 20261209-a"
      "latency 20261209-a,20261209-b --budgets budgets.json"
      "quiz 20261209-run --label quiz"
      "quiz 20261209-run --label quiz --every 4"
      "quiz 20261209-run --without-chronicle"
      "judge-story 20261209-run"
      "judge-story 20261209-run --repeats 3 --as qwen --scenarios a,b --seeds 1,2"
      "voice stories/story"
      "voice stories/story --out voice.json --voice http://127.0.0.1:8766"
      "dump .run/dump"
      "cassette rekey tests/RPGGen.Engine.Tests/cassettes/compass"
      "illustrate stories/story"
      "illustrate stories/story --pages 0,2,5-6"
      "music draw --moods calm,battle --takes 1 --seconds 30 --out .run/music"
      "music graph --out graph.json"
      "music moods 20261209-run"
      "images draw --label images"
      "images draw --set dev --label images --reseed b --scenarios a,b --pages 0-3"
      "images draw --reseed b --style ink"
      "images draw --from 20261209-run --seed 2 --label from-run"
      "images judge 20261209-161932-img-base-a"
      "images judge 20261209-run --repeats 3"
      "images judge 20261209-run --as smoke --scenarios compass-shore --pages 1"
      "images sheets 20261209-run"
      "images sheets 20261209-run --as smoke"
      "images compare 20261209-a 20261209-b"
      "images compare 20261209-a,20261209-c 20261209-b --as smoke"
      "images calibrate 20261209-run"
      "images calibrate 20261209-run --sweep"
      "images calibrate 20261209-run --threshold 0.65 --as smoke"
      "images faults draw --label faults"
      "images label 20261209-run"
      "images label 20261209-run --faults"
      "images label 20261209-run --all --out labels.json --port 8790 --no-open"
      "compare 20261209-a 20261209-b"
      "compare 20261209-a,20261209-c 20261209-b,20261209-d --all" ]

[<Tests>]
let tests =
    testList
        "eval command lines"
        [ test "every documented command line parses" {
              for line in documented do
                  Expect.equal (planned line) (Ok()) line
          }

          test "every command has a documented line" {
              let starts (command: Args.Spec) (line: string) =
                  let tokens = words line

                  tokens.Length >= command.Words.Length && List.take command.Words.Length tokens = command.Words

              for command in Args.commands do
                  Expect.isTrue (documented |> List.exists (starts command)) (Args.nameOf command)
          }

          test "an unknown flag stops every command" {
              for command in Args.commands do
                  let line =
                      command.Words @ (command.Arguments |> List.map (fun _ -> "x")) @ [ "--notebok" ]
                      |> String.concat " "

                  refused line "unknown flag --notebok"
          }

          test "a typo in an arm flag is refused, not run as the head arm" {
              refused "run dev --notebok --label notebook" "unknown flag --notebok"
              refused "run dev --recal" "unknown flag --recal"
              refused "run dev --fail-foward" "unknown flag --fail-foward"
              // A flag of another command is unknown here too.
              refused "labelled --seeds 3" "unknown flag --seeds"
          }

          test "a bad number is refused" {
              refused "labelled --repeats x" "--repeats takes a whole number"
              refused "resolver-labelled --repeats 0" "--repeats takes a whole number"
              refused "run dev --seeds 0" "--seeds takes a whole number"
              refused "run dev --seeds 2.5" "--seeds takes a whole number"
              refused "quiz 20261209-run --every -1" "--every takes a whole number"
              refused "quiz 20261209-run --every x" "--every takes a whole number"
              refused "images draw --from run --seed none" "--seed takes a whole number"
              refused "images label run --port 70000" "--port takes a port"
              refused "images calibrate run --threshold 1.5" "--threshold takes a number from 0 to 1"
              refused "images calibrate run --threshold 0,65" "--threshold takes a number from 0 to 1"
              refused "voice stories/story --voice 127.0.0.1:8766" "--voice takes an http address"
              refused "illustrate stories/story --pages x" "--pages takes numbers and ranges"
              refused "images judge run --pages 3-1" "--pages takes numbers and ranges"
              refused "judge-story run --seeds a,b" "--seeds takes numbers and ranges"
          }

          test "a flag takes its value, never the next flag" {
              refused "labelled --label --repeats 3" "--label needs a value"
              refused "run dev --label" "--label needs a value"
          }

          test "a flag given twice is refused" { refused "run dev --seeds 3 --seeds 2" "--seeds given twice" }

          test "a missing or stray argument is refused" {
              refused "run" "missing <set>"
              refused "run --seeds 3" "missing <set>"
              refused "compare a b c" "unexpected argument 'c'"
              refused "resolver-rescore run junk" "unexpected argument 'junk'"
              refused "labelled confirm" "unexpected argument 'confirm'"
              refused "images compare base" "missing <new>"
          }

          test "an unknown command or none at all is refused with the full usage" {
              refused "" "no command given"
              refused "nonsense" "unknown command 'nonsense'"

              match Cli.plan [ "nonsense" ] with
              | Error failure -> Expect.stringContains failure.Usage "RPGGen.Eval images label" "every command listed"
              | Ok _ -> failtest "accepted"
          }

          test "a bad value or a clash is refused before the work starts" {
              refused "labelled --set nope" "unknown set 'nope'"
              refused "labelled --set fight-orders-nope" "unknown set 'nope'"
              refused "resolver-labelled --set nope" "unknown set 'nope'"
              refused "moves --set nope" "unknown move set 'nope'"
              refused "recruit --set nope" "unknown recruit set 'nope'"
              refused "invite --set nope" "unknown invite set 'nope'"
              refused "invite --people" "--people needs --pages"
              refused "invite --animals" "--animals needs --pages"
              refused "invite --pages --people --animals" "not both"
              refused "strays --set nope" "unknown strays set 'nope'"
              refused "companions --set nope" "unknown companions set 'nope'"
              refused "briefs --set nope" "unknown brief set 'nope'"
              refused "briefs --set blind --arcs" "--arcs has its own set"
              refused "setpieces --set nope" "unknown set-piece set 'nope'"
              refused "setpieces --check --repeats 2" "--check asks nothing"
              refused "cast --set nope" "unknown cast set 'nope'"
              refused "cast --repeats 2" "--repeats needs --tiebreak"
              refused "run dev --difficulty brutal" "unknown difficulty 'brutal'"
              refused "play --record folder --script lines.txt" "do not go together"
              refused "images draw --from run --set dev" "do not go together"
              // #236: "," names no run; refused with exit 2 and the usage line.
              refused "compare , new" "no baseline run named"
              refused "compare base ," "no new run named"
              refused "images compare , new" "no baseline run named"
              refused "images draw --seed 2" "--seed needs --from"
              refused "images calibrate run --sweep --threshold 0.6" "do not go together"
              refused "images label run --faults --all" "do not go together"
          }

          test "a flag reads as its kind" {
              let parsed =
                  match Args.parse (words "voice stories/story --voice http://127.0.0.1:8766 --out voice.json") with
                  | Ok parsed -> parsed
                  | Error failure -> failtest failure.Problem

              Expect.equal parsed.Arguments [ "stories/story" ] "the argument"
              Expect.equal (Args.text "--out" parsed) (Some "voice.json") "text"
              Expect.equal (Args.address "--voice" parsed) (Some(System.Uri "http://127.0.0.1:8766")) "address"

              match Args.parse (words "images calibrate run --threshold 0.65") with
              | Ok parsed -> Expect.equal (Args.fraction "--threshold" parsed) (Some 0.65) "invariant decimal"
              | Error failure -> failtest failure.Problem

              match Args.parse (words "run dev --seeds 2 --no-notebook") with
              | Ok parsed ->
                  Expect.equal (Args.number "--seeds" parsed) (Some 2) "count"
                  Expect.isTrue (Args.has "--no-notebook" parsed) "switch"
              | Error failure -> failtest failure.Problem
          }

          test "reading a flag a command does not declare is a programming error" {
              match Args.parse [ "play" ] with
              | Ok parsed -> Expect.throws (fun () -> Args.has "--notebook" parsed |> ignore) "undeclared"
              | Error failure -> failtest failure.Problem
          } ]
