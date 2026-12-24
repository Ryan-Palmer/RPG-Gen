/// The music behind the page (#47): lists and serves the shared library's clips (Engine Music), and counts the reader's
/// votes for them (#320). The page asks only when the reader has turned music on.
module RPGGen.Server.Music

open System
open System.IO
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies // after Giraffe: its json is ours

type Source =
    /// The clips `RPGGen.Eval music draw` made. An empty or missing folder is a library with no music.
    | Library of folder: string
    /// The fake engine's placeholder: short tones made in memory (no files, no GPU), two for each mood but
    /// Battle, which has one. Votes are not kept.
    | FakeTones

/// A clip as the page gets it: its mood, its address and how well it is liked (Engine Music.liking).
type ClipView =
    { Mood: string
      Url: string
      Liking: float }

let private fakes =
    [ for mood in MusicMoods.all do
          for take in 1 .. (if mood.IsBattle then 1 else 2) -> mood, $"{MusicMoods.key mood}-{take}.mp3" ]

/// A placeholder: four seconds of a quiet tone, higher for each clip, as a WAV.
let private tone (file: string) =
    let rate = 8000
    let pitch = 110.0 * float (2 + List.findIndex (snd >> (=) file) fakes)

    let pcm =
        Array.init (4 * rate) (fun sample ->
            BitConverter.GetBytes(int16 (2000.0 * sin (2.0 * Math.PI * pitch * float sample / float rate))))
        |> Array.concat

    Array.append (Speech.wavHeader rate pcm.Length) pcm

let private files (source: Source) : (MusicMoods.MusicMood * string) list =
    match source with
    | FakeTones -> fakes
    | Library folder when Directory.Exists folder ->
        Directory.GetFiles folder
        |> Array.map (fun path -> FileInfo(path).Name)
        |> Array.sort
        |> Array.choose (fun file -> Music.takeOf file |> Option.map (fun (mood, _) -> mood, file))
        |> List.ofArray
    | Library _ -> []

let private view (mood: MusicMoods.MusicMood) (file: string) (liking: float) =
    { Mood = MusicMoods.key mood
      Url = $"/api/music/{file}"
      Liking = liking }

/// GET /api/music: every clip there is.
let list (source: Source) : HttpHandler =
    fun next ctx ->
        json
            (files source
             |> List.map (fun (mood, file) ->
                 match source with
                 | FakeTones -> Music.unheard
                 | Library folder ->
                     Music.recordOf folder file |> Result.map Music.liking |> Result.defaultValue Music.unheard
                 |> view mood file))
            next
            ctx

/// GET /api/music/<file>: a clip the list names, and nothing else.
let clip (source: Source) (file: string) : HttpHandler =
    match files source |> List.tryFind (fun (_, name) -> name = file), source with
    | Some _, FakeTones -> setContentType "audio/wav" >=> setBody (tone file)
    | Some _, Library folder -> setContentType "audio/mpeg" >=> streamFile true (Path.Combine(folder, file)) None None
    | None, _ -> problem 404 "no such clip"

/// POST /api/music/<file>/ended and /refreshed (#320): count the vote; the clip as it now stands. A refresh also asks
/// `maker` for a new clip of the mood.
let vote (source: Source) (maker: NewMusic.Maker option) (vote: Music.Vote) (file: string) : HttpHandler =
    match files source |> List.tryFind (fun (_, name) -> name = file), source with
    | None, _ -> problem 404 "no such clip"
    | Some(mood, _), FakeTones -> json (view mood file Music.unheard)
    | Some(mood, _), Library folder ->
        if vote.IsRefreshed then
            maker |> Option.iter (NewMusic.want mood)

        match Music.vote folder file vote with
        | Ok record -> json (view mood file (Music.liking record))
        | Error error ->
            Log.write "Music" (Log.because $"{file}: the vote was not kept" error)
            problem 500 error

let endpoints (source: Source) (maker: NewMusic.Maker option) =
    [ EndpointRouting.Routers.GET
          [ EndpointRouting.Routers.route "/api/music" (list source)
            EndpointRouting.Routers.routef "/api/music/%s" (clip source) ]
      EndpointRouting.Routers.POST
          [ EndpointRouting.Routers.routef "/api/music/%s/ended" (vote source maker Music.Ended)
            EndpointRouting.Routers.routef "/api/music/%s/refreshed" (vote source maker Music.Refreshed) ] ]
