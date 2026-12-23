// The listening test of #345: eight made-up people, each with a voice from the words sent before and from the words sent
// now, saying the same line as play speaks it (from the designed clip).
//   dotnet fsi spikes/voices-345/samples.fsx <new folder> [takes] [fake]
// Needs the voice sidecar on 8766 (GPU: about 6 GB); `fake` uses the fake speaker. Build RPGGen.slnx first. Writes
// <n>-<who>-old.wav and <n>-<who>-new.wav, and index.txt with the words each was made from. `takes` instead designs each
// child's voice 8 times from each words, old and new in turn, and saves the designed clips (<n>-<who>-old-<take>.wav): one
// voice of each says nothing about the words, since the same words twice differ as much (docs/design/npc-voices.md, 11).
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open RPGGen.Server

let args = fsi.CommandLineArgs |> Array.tail |> List.ofArray
let folder = args.Head
let isFake = List.contains "fake" args
let http = new HttpClient(Timeout = TimeSpan.FromMinutes 2.0)
let speaker = if isFake then Voice.fake 0.0 else Speech.sidecar http Speech.defaultAddress
let wait (work: Task<'result>) = work.GetAwaiter().GetResult()
let line = "\"I saw the boat go out before the bell rang, and nobody has come back. Will you go and look for them?\""
Directory.CreateDirectory folder |> ignore

/// Stop past 30.5 GB of GPU memory in use, by everything on it.
let checkMemory () =
    if not isFake then
        let ask = ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits")
        ask.RedirectStandardOutput <- true

        match Process.Start ask with
        | null -> failwith "nvidia-smi did not start"
        | asked ->
            use asked = asked
            let used = asked.StandardOutput.ReadToEnd().Trim() |> int
            if used > 30_500 then failwith $"{used} MiB of GPU memory in use: stopped"

/// Any character, for the fields a voice does not read.
let anyone =
    (SpeakerSet.load (Path.Combine(__SOURCE_DIRECTORY__, "../../evals/speakers/dev.jsonl"))).Head.People.Head

/// File name, name, pronouns, look, and what the words began with before #345.
let people =
    [ "1-boy", "Pip", Pronouns.He, "a skinny boy of nine, patched coat", "A man"
      "2-girl", "Wren", Pronouns.She, "A girl, slight, red braids, a grey smock, freckles.", "A woman"
      "3-dwarf-boy", "Odd", Pronouns.He, "A dwarf boy, sturdy, short black hair, a leather apron.", "A man"
      "4-child", "Moth", Pronouns.They, "A child, small, cropped fair hair, a coat too big for them.", "A person with an androgynous voice"
      "5-old-woman", "Hesper", Pronouns.She, "An old woman, slight, white hair in a bun, a black shawl.", "A woman"
      "6-old-man", "Corin", Pronouns.He, "An old dwarf man, stout, a grey beard, a patched sea coat.", "A man"
      "7-guard-he", "Guard", Pronouns.He, "a stout man in a blue-and-gold livery", "A man"
      "8-guard-she", "Guard 2", Pronouns.She, "a tall woman in a blue-and-gold livery", "A woman" ]

/// Design a voice from the words, as play does.
let design (words: string) =
    checkMemory ()

    wait (speaker.Design words Clips.words CancellationToken.None)
    |> Result.map (fun wav -> { Text = Clips.words; Wav = wav }: Speech.Clip)

/// The line in this voice, as a WAV. Fails when the sidecar does.
let say (clip: Speech.Clip) =
    let sentences = Speech.lines (Speakers.quotes line |> List.map (fun quote -> quote, clip)) line

    task {
        let! chunks =
            sentences
            |> List.indexed
            |> TaskSeq.ofList
            |> TaskSeq.collect (fun (index, (text, voice)) ->
                taskSeq {
                    let! speech = speaker.Speak text voice (index = 0) CancellationToken.None
                    yield! (speech |> Result.defaultWith failwith).Pcm
                })
            |> TaskSeq.toListAsync

        let pcm = Array.concat chunks
        return Array.append (Speech.wavHeader Speech.defaultRate pcm.Length) pcm
    }
    |> wait

/// Save the line and give its index line. A refused design or a failed line is said there, and the run goes on.
let save (name: string) (words: string) clip =
    match clip with
    | Error error -> $"{name}: REFUSED ({error}); {words}"
    | Ok clip ->
        try
            File.WriteAllBytes(Path.Combine(folder, $"{name}.wav"), say clip)
            $"{name}.wav: {words}"
        with error ->
            $"{name}: NOT SPOKEN ({error.Message}); {words}"

let clock = Stopwatch.StartNew()
let index = Path.Combine(folder, "index.txt")
if File.Exists index then failwith $"{folder} already holds samples: give a new folder"
File.WriteAllLines(index, [ $"""Every file says: {if List.contains "takes" args then Clips.words else line}""" ])

/// The words sent now for this person.
let wordsNow name pronouns look =
    { anyone with
        Id = CharacterId(Slug.ofName name)
        Name = name
        Pronouns = Some pronouns
        Class = None
        StatBlock = None
        Concept = ""
        Visual = look }
    |> Clips.description None
    |> Option.get

/// Each child's voice designed up to 8 times from the old words and from the new, a round of all four at a time. No round
/// starts after 8 minutes (one takes about a minute), so a slow run has fewer takes of everyone, never a child left out.
let takes () =
    for take in 1..8 do
        for file, name, pronouns, look, before in (if clock.Elapsed.TotalMinutes < 8.0 then List.truncate 4 people else []) do
            for which, words in [ "old", $"{before}, {look}"; "new", wordsNow name pronouns look ] do
                let said =
                    match design words with
                    | Error error -> $"{file}-{which}-{take}: REFUSED ({error}); {words}"
                    | Ok clip ->
                        File.WriteAllBytes(Path.Combine(folder, $"{file}-{which}-{take}.wav"), clip.Wav)
                        $"{file}-{which}-{take}.wav: {words}"

                printfn "%s" said
                File.AppendAllLines(index, [ said ])

/// Before #345 the second guard spoke in the first one's voice, so the first's old clip is carried along.
let pairs () =
    people
    |> List.fold
        (fun (firstGuard: (string * Result<Speech.Clip, string>) option) (file, name, pronouns, look, before) ->
            let newWords = wordsNow name pronouns look
            let ownWords = $"{before}, {look}"

            let oldWords, oldClip =
                match firstGuard with
                | Some(words, clip) -> $"the voice of 7-guard-he-old ({words})", clip
                | None -> ownWords, design ownWords

            let lines =
                [ save $"{file}-old" oldWords oldClip
                  save $"{file}-new" newWords (design newWords)
                  if firstGuard.IsNone && ownWords = newWords then
                      "  (the same words twice: any difference is chance)" ]

            lines |> List.iter (printfn "%s")
            File.AppendAllLines(index, lines)
            if name = "Guard" then Some(ownWords, oldClip) else None)
        None
    |> ignore

if List.contains "takes" args then takes () else pairs ()
printfn "done in %.0f s" clock.Elapsed.TotalSeconds
