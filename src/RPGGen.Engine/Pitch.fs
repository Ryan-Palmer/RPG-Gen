/// How high a voice speaks (#345): a child's clip is made a few times and the highest is kept (docs/design/npc-voices.md,
/// section 12). Pure: samples in, hertz out.
module RPGGen.Engine.Pitch

open System

/// The pitches looked for: under the lowest man and over the highest child, so what falls outside a child's range is seen.
let private from, private upTo = 60, 500

/// The highest a child's voice is believed to be. Over it, the reading is wrong or the voice is a squeak.
let ceiling = 400.0

/// A frame repeats itself at least this well where there is a voice (1: exactly).
let private voiced = 0.8

/// Of the periods that fit nearly as well as the best, the shortest: twice the period fits as well as the period does, and
/// would read as an octave too low. Any looser, and a strong overtone would read as an octave too high.
let private nearly = 0.93

/// How well `sound` repeats after `lag` samples, over the `size` from `start`: 1 exactly, 0 not at all. Loops with
/// mutable locals (the CLAUDE.md exception): some 12 million steps a clip.
let private repeats (sound: float array) start size lag =
    let mutable product, here, there = 0.0, 0.0, 0.0

    for index in start .. start + size - 1 do
        let one, other = sound[index], sound[index + lag]
        product <- product + one * other
        here <- here + one * one
        there <- there + other * other

    if here = 0.0 || there = 0.0 then 0.0 else product / sqrt (here * there)

/// The middle pitch of a clip while it speaks, in hertz. None: no WAV as the sidecar writes them (16-bit mono, 44 bytes of
/// header), or too little voice to say.
let ofWav (wav: byte array) : float option =
    let written = if wav.Length <= 44 then 0 else BitConverter.ToInt32(wav, 24)

    if written < 8_000 then
        None
    else
        let fold = max 1 (written / 12_000)
        let rate = written / fold

        let sound =
            Array.init ((wav.Length - 44) / 2 / fold) (fun index ->
                let at = 44 + 2 * fold * index
                Seq.init fold (fun step -> float (BitConverter.ToInt16(wav, at + 2 * step))) |> Seq.average)

        let size, shortest, longest = rate / 25, rate / upTo, rate / from
        let starts = [| 0..size .. sound.Length - size - longest - 1 |]

        let loud =
            starts
            |> Array.map (fun start -> Array.sumBy (fun value -> value * value) sound[start .. start + size - 1])

        let quiet = if loud.Length = 0 then 0.0 else 0.015 * Array.max loud

        let pitches =
            Array.zip starts loud
            |> Array.filter (fun (_, energy) -> energy > quiet)
            |> Array.choose (fun (start, _) ->
                let fits = Array.init (longest - shortest + 1) (fun step -> repeats sound start size (shortest + step))
                let best = Array.max fits

                if best < voiced then
                    None
                else
                    seq { 1 .. fits.Length - 2 }
                    |> Seq.tryFind (fun step ->
                        fits[step] >= nearly * best && fits[step] >= fits[step - 1] && fits[step] >= fits[step + 1])
                    |> Option.map (fun step -> float rate / float (shortest + step)))
            |> Array.sort

        if pitches.Length < 20 then None else Some pitches[pitches.Length / 2]

/// The highest of a child's clips, by those with a reading a child can have (`ceiling`); the first when none has one.
/// One clip is not measured.
let highest (clips: byte array list) : byte array option =
    match clips with
    | []
    | [ _ ] -> List.tryHead clips
    | _ ->
        clips
        |> List.choose (fun clip -> ofWav clip |> Option.map (fun pitch -> pitch, clip))
        |> List.filter (fun (pitch, _) -> pitch <= ceiling)
        |> List.sortByDescending fst
        |> List.map snd
        |> List.tryHead
        |> Option.orElse (List.tryHead clips)
