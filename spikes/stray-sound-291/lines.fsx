// New lines for #291, one WAV and its words per /speak call, so voice/check_tails.py can count the strays.
//   dotnet fsi lines.fsx <output folder> <clips folder> <calls by people> <calls by the narrator> [fake]
// <clips folder> holds the designed voices of #46 (*-clip.wav). Run it against a sidecar WITHOUT the cut (v2's before
// #291 is merged), or there is nothing to count. `fake` uses the fake speaker. Build src/RPGGen.Server first.
#r "../../src/RPGGen.Server/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Server/bin/Debug/net11.0/RPGGen.Server.dll"

open System
open System.IO
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Engine
open RPGGen.Server

/// Each is cut as play cuts it (Speech.sentences). The last lines end as a real word could be taken for a stray: alone,
/// after a pause the voice may make long.
let texts =
    [ "Who goes there?"
      "Mind your own business, and mind the tide while you are at it."
      "They moved it with such haste, as if the saints themselves were weeping."
      "I saw a dark boat, and a man who never looked up."
      "Do not ask me for his name."
      "Then you have come too late."
      "It went out on the tide."
      "He knows more than that. Ask him who paid for the boat."
      "Sit down then, and tell me what you want."
      "The fog lies thick on the chapel steps, and the rope hangs cut where the bell should be."
      "Wait. No."
      "Think carefully before you answer. Yes."
      "I told them everything... gone."
      "There is only one thing left to say — run."
      "You want the truth? Fine."
      "He was here. And then he was not."
      "I will not help you. Ever."
      "Leave it, friend. Please."
      "It was never silver... tin."
      "Listen to me very carefully; stop." ]
    |> List.collect Speech.sentences

match fsi.CommandLineArgs |> Array.tail |> List.ofArray with
| folder :: clips :: people :: narrator :: rest ->
    let http = new HttpClient(Timeout = Timeout.InfiniteTimeSpan)

    let speaker =
        if rest = [ "fake" ] then Voice.fake 0.0 else Speech.sidecar http Speech.defaultAddress

    let voices =
        Directory.GetFiles(clips, "*-clip.wav")
        |> Array.sort
        |> Array.map (fun path ->
            Path.GetFileName(path).Replace("-clip.wav", ""),
            Some({ Text = Clips.words; Wav = File.ReadAllBytes path }: Speech.Clip))

    let calls (count: int) (speakers: (string * Speech.Clip option) array) =
        List.init count (fun index ->
            let name, clip = speakers[index % speakers.Length]
            // Every voice says every text before any says one again.
            $"{name}-%04d{index}", texts[(index / speakers.Length + index) % texts.Length], clip)

    Directory.CreateDirectory folder |> ignore

    for name, text, clip in calls (int people) voices @ calls (int narrator) [| "narrator", None |] do
        let pcm =
            task {
                match! speaker.Speak text clip false CancellationToken.None with
                | Error error -> return failwith $"{name}: {error}"
                | Ok speech ->
                    let! chunks = TaskSeq.toListAsync speech.Pcm
                    return Array.concat chunks
            }

        let pcm = pcm.GetAwaiter().GetResult()
        File.WriteAllBytes(Path.Combine(folder, $"{name}.wav"), Array.append (Speech.wavHeader Speech.defaultRate pcm.Length) pcm)
        File.WriteAllText(Path.Combine(folder, $"{name}.txt"), text)
        printfn "%s: %s" name text
| _ -> failwith "use: lines.fsx <output folder> <clips folder> <calls by people> <calls by the narrator> [fake]"
