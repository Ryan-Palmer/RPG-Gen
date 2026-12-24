// #351: the Interpreter's raw answer on the lines of seen.tsv or blind.tsv, each in its own story as it stood (or on its
// fixture), asked as head asks it and as this build asks it, turn about. Both arms' requests come from `requests.fsx`, run
// in each build. NEEDS THE GPU.
//   dotnet fsi spikes/skill-351/replay.fsx <head requests> <new requests>
//   dotnet fsi spikes/skill-351/replay.fsx head|new <that arm's requests>      (one arm alone)
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The Interpreter's temperature in play (`Steps/Shared.fs`). `Llm.jsonWithLogprobs` asks at 0, where repeats show almost none
/// of play's noise, so the request is changed on its way out. The runs of sections 6 (first note) and 4 (second) asked at 0.
type AtPlayTemperature(inner: HttpMessageHandler) =
    inherit DelegatingHandler(inner)

    member private _.Send'(request, ct) = base.SendAsync(request, ct)

    override this.SendAsync(request, ct) =
        task {
            if request.Method = HttpMethod.Post then
                let! body = request.Content.ReadAsStringAsync ct
                let changed = body.Replace("\"temperature\":0,", "\"temperature\":0.2,")

                if changed = body then
                    failwith "the request has no temperature to change"

                request.Content <- new StringContent(changed, Encoding.UTF8, "application/json")

            return! this.Send'(request, ct)
        }

let http = new HttpClient(new AtPlayTemperature(new HttpClientHandler()), Timeout = TimeSpan.FromMinutes 10.)

type Request =
    { Label: string
      Where: string
      Actor: string
      Input: string
      System: string
      Schema: string
      User: string }

let requests (file: string) =
    match Jsonl.read<Request> file with
    | Ok lines -> lines
    | Error error -> failwith error

/// Each arm to ask, with its requests.
let arms =
    match List.ofArray fsi.CommandLineArgs |> List.tail with
    | [ ("head" | "new") as arm; file ] -> [ arm, requests file ]
    | [ head; now ] -> [ "head", requests head; "new", requests now ]
    | _ -> failwith "give both arms' requests, or one arm's name and its requests"

if arms |> List.map (snd >> List.map (fun line -> line.Label, line.Where, line.Actor, line.User)) |> List.distinct |> List.length > 1 then
    failwith "the arms do not ask about the same lines in the same words"

/// What the hero's acts were written as, and the reason of a check.
let written (actor: string) (actions: PlannedAction list) =
    actions
    |> List.filter (fun action -> Id.character action.Actor = actor)
    |> List.map (fun action ->
        match action.Kind with
        | Check(reason, SkillCheck skill, _, _, _) -> $"skill:{skill}", reason
        | Check(reason, AbilityCheck ability, _, _, _) -> $"plain:{ability}", reason
        | Check(reason, SavingThrow ability, _, _, _) -> $"save:{ability}", reason
        | Contest(SkillCheck skill, _, _) -> $"skill:{skill}", "contest"
        | Contest(AbilityCheck ability, _, _) -> $"plain:{ability}", "contest"
        | Contest(SavingThrow ability, _, _) -> $"save:{ability}", "contest"
        | Attack _ -> "attack", ""
        | NoRoll _ -> "none", ""
        | Impossible _ -> "impossible", ""
        | other -> (string other).Split(' ')[0], "")

/// What the model would have written where each kind of check begins: the odds from before the grammar, best first.
let wantedAt (tokens: (string * Map<string, float>) list) =
    [ for index, (token, _) in List.indexed tokens do
          if token.Trim('"') = "check" then
              match tokens |> List.skip (index + 1) |> List.tryFind (fun (token, _) -> token |> Seq.exists System.Char.IsLetter) with
              | Some(token, tops) ->
                  let best = tops |> Map.toList |> List.sortByDescending snd |> List.truncate 4 |> List.map (fun (word, odds) -> $"{word} {odds:F2}") |> String.concat ", "
                  $"{token} < {best}"
              | None -> () ]
    |> String.concat "; "

let ask (line: Request) =
    (Llm.jsonWithLogprobs http Llm.defaults line.System line.User "Interpretation" line.Schema 800 CancellationToken.None).Result
    |> fst
    |> Result.bind (fun reply ->
        Json.deserialize<Interpretation> reply.Text
        |> Result.map (fun answer -> written line.Actor answer.Actions, wantedAt reply.Tokens))

(ModelGuard.detect "before the replay").Result |> ignore

let results =
    [ for index in 0 .. (snd arms.Head).Length - 1 do
          // Turn about, so neither arm always finds the prompt cache warm.
          for arm, lines in (if index % 2 = 0 then arms else List.rev arms) do
              let line = lines[index]

              match ask line with
              | Error error ->
                  printfn "ERROR %s %s: %s" arm line.Where error
                  arm, line.Label, []
              | Ok(kinds, odds) ->
                  let shown = kinds |> List.map (fun (kind, reason) -> $"{kind} ({reason})") |> String.concat " + "
                  printfn "%s\t%s\t%s\t%s\t%s\t%s\t%s" arm line.Label line.Where line.Actor line.Input shown odds
                  arm, line.Label, kinds ]

let body = set [ "Athletics"; "Acrobatics" ]
let skillsOf (label: string) = if label.StartsWith "skill:" then Set.ofArray (label.Substring(6).Split '|') else Set.empty
let isPlain (kind: string, _) = kind.StartsWith "plain:"
let isSave (kind: string, _) = kind.StartsWith "save:"
let isSkill (kind: string, _) = kind.StartsWith "skill:"
let rolls (kind: string, reason) = isPlain (kind, reason) || isSkill (kind, reason) || kind = "attack" || isSave (kind, reason)
let names (_, reason: string) = [ "athletics"; "acrobatics" ] |> List.exists (reason.ToLowerInvariant().StartsWith)

for arm, _ in arms do
        // A line whose answer failed or gave the hero no act stays in its group, as one that did not roll.
        let own = results |> List.filter (fun (of', _, _) -> of' = arm) |> List.map (fun (_, label, kinds) -> label, kinds)
        let count group test = group |> List.filter (snd >> List.exists test) |> List.length
        let bodies = own |> List.filter (fun (label, _) -> not (skillsOf label).IsEmpty && Set.isSubset (skillsOf label) body)
        let others = own |> List.filter (fun (label, _) -> not (skillsOf label).IsEmpty && not (Set.isSubset (skillsOf label) body))
        let force = own |> List.filter (fun (label, _) -> label = "force")
        let easy = own |> List.filter (fun (label, _) -> label = "none")
        let right (group: (string * (string * string) list) list) = group |> List.filter (fun (label, kinds) -> kinds |> List.exists (fun (kind, _) -> skillsOf label |> Set.exists (fun skill -> kind = $"skill:{skill}"))) |> List.length

        printfn
            "TOTAL %s | body %d: plain %d, right skill %d, save %d, no roll %d | reason names a skill %d, written plain %d | force %d: plain %d, skill Athletics %d, save %d, no roll %d | other skills %d: right %d, plain %d | none %d: rolls %d, plain %d | no act or no answer %d"
            arm
            bodies.Length (count bodies isPlain) (right bodies) (count bodies isSave) (bodies |> List.filter (snd >> List.exists rolls >> not) |> List.length)
            (count own names) (count own (fun kind -> names kind && isPlain kind))
            force.Length (count force isPlain) (count force (fun (kind, _) -> kind = "skill:Athletics")) (count force isSave) (force |> List.filter (snd >> List.exists rolls >> not) |> List.length)
            others.Length (right others) (count others isPlain)
            easy.Length (count easy rolls) (count easy isPlain)
            (own |> List.filter (snd >> List.isEmpty) |> List.length)
