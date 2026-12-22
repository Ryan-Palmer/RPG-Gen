/// The music behind the page (#47): lists and serves the shared library's clips (Engine Music). The page asks only when
/// the reader has turned music on.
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
    /// The fake engine's placeholder: one short tone per mood, made in memory (no files, no GPU).
    | FakeTones

/// A clip as the page gets it: its mood and its address.
type ClipView = { Mood: string; Url: string }

/// A placeholder: four seconds of a quiet tone, higher for each mood, as a WAV.
let private tone (mood: MusicMoods.MusicMood) =
    let rate = 8000
    let pitch = 110.0 * float (2 + List.findIndex ((=) mood) MusicMoods.all)

    let pcm =
        Array.init (4 * rate) (fun sample ->
            BitConverter.GetBytes(int16 (2000.0 * sin (2.0 * Math.PI * pitch * float sample / float rate))))
        |> Array.concat

    Array.append (Speech.wavHeader rate pcm.Length) pcm

let private files (source: Source) : (MusicMoods.MusicMood * string) list =
    match source with
    | FakeTones -> MusicMoods.all |> List.map (fun mood -> mood, $"{MusicMoods.key mood}-1.mp3")
    | Library folder when Directory.Exists folder ->
        Directory.GetFiles folder
        |> Array.map (fun path -> FileInfo(path).Name)
        |> Array.sort
        |> Array.choose (fun file -> Music.moodOf file |> Option.map (fun mood -> mood, file))
        |> List.ofArray
    | Library _ -> []

/// GET /api/music: every clip there is.
let list (source: Source) : HttpHandler =
    fun next ctx ->
        json
            (files source
             |> List.map (fun (mood, file) ->
                 { Mood = MusicMoods.key mood
                   Url = $"/api/music/{file}" }))
            next
            ctx

/// GET /api/music/<file>: a clip the list names, and nothing else.
let clip (source: Source) (file: string) : HttpHandler =
    match files source |> List.tryFind (fun (_, name) -> name = file), source with
    | Some(mood, _), FakeTones -> setContentType "audio/wav" >=> setBody (tone mood)
    | Some _, Library folder -> setContentType "audio/mpeg" >=> streamFile true (Path.Combine(folder, file)) None None
    | None, _ -> problem 404 "no such clip"

let endpoints (source: Source) =
    [ EndpointRouting.Routers.GET
          [ EndpointRouting.Routers.route "/api/music" (list source)
            EndpointRouting.Routers.routef "/api/music/%s" (clip source) ] ]
