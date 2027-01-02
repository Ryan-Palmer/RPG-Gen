/// The pictures of a story's own things (#649): what somebody in the party carries that no shared picture tells of
/// (`ItemPicture`) is painted once, from its name and the words on its card, in the quiet between requests (`NewMusic`).
module RPGGen.Server.Keepsakes

open System
open System.Collections.Concurrent
open System.IO
open System.Security.Cryptography
open System.Text
open System.Threading.Tasks
open FsToolkit.ErrorHandling
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server.Replies

/// What the painter and the pages share: shared sinks (the CLAUDE.md exception).
type Bench =
    {
        /// The story last written or opened: its things are painted.
        Latest: string ref
        /// The things whose picture the reader wants painted again, by story and id.
        Again: ConcurrentDictionary<string * string, unit>
        /// The files that could not be painted: each again when the server next starts.
        Failed: ConcurrentDictionary<string, unit>
        /// Told when there may be something to paint.
        Asked: Event<unit>
        /// Can anything be painted here? (`--comfy off`)
        Paints: bool
    }

let bench (paints: bool) =
    { Latest = ref ""
      Again = ConcurrentDictionary()
      Failed = ConcurrentDictionary()
      Asked = Event<unit>()
      Paints = paints }

/// This story is the one being played: its things may want painting.
let turnTo (bench: Bench) (storyId: string) =
    bench.Latest.Value <- storyId
    bench.Asked.Trigger()

/// A story was deleted: nothing more is painted for it.
let forget (bench: Bench) (storyId: string) =
    if bench.Latest.Value = storyId then
        bench.Latest.Value <- ""

    for id, thing in bench.Again.Keys do
        if id = storyId then
            bench.Again.TryRemove((id, thing)) |> ignore

/// The words a thing is painted from, or None when it is an ordinary one, which the shared picture shows. Nothing that its
/// card does not tell: what is secret about it stays so.
let words (item: Item) =
    let name = (Cues.ownName item).Replace('-', ' ').Trim()
    let described = not (String.IsNullOrWhiteSpace item.Description)

    let kind =
        match item.Kind with
        | Weapon key -> $", a medieval weapon of the kind {key.Replace('-', ' ')}"
        | Armor "shield" -> ", a shield"
        | Armor key -> $", a piece of armour of the kind {key.Replace('-', ' ')}, empty, seen from the front"
        | Gear
        | Treasure _ -> ""

    let isOrdinary = ItemPicture.isPlain name || (not described && (ItemPicture.file item).IsSome)

    if name = "" || isOrdinary then None else Some $"{name}{kind}. {item.Description}"

let private folder = "things"

/// The start of its files' names: another name or description is another picture.
let private stem (item: Item) (words: string) =
    let hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes words))
    $"{Id.item item.Id}-{hash[..7]}"

/// How many times it was painted, by its files: `<stem>.<take>.png`.
let private takes (root: Store.StoriesRoot) (storyId: string) (stem: string) =
    let folder = Path.Combine(Store.folder root storyId, folder)

    Seq.initInfinite (fun index -> index + 1)
    |> Seq.takeWhile (fun take -> File.Exists(Path.Combine(folder, $"{stem}.{take}.png")))
    |> Seq.length

let private relative (stem: string) (take: int) = $"{folder}/{stem}.{take}.png"

/// The party's things that have a picture of their own, or should: each with the words, and the number of its pictures.
let private own (root: Store.StoriesRoot) (story: Store.Story) =
    (StoryView.ofStory story).Party
    |> List.collect _.Items
    |> List.choose (fun shown -> story.World.Items |> Map.tryFind (ItemId shown.Id))
    |> List.choose (fun item -> words item |> Option.map (fun words -> item, words))
    |> List.map (fun (item, words) ->
        let stem = stem item words

        {| Id = Id.item item.Id
           Words = words
           Stem = stem
           Takes = takes root story.Header.Id stem |})

/// What a log is told names no thing: the story is the player's own.
let painter
    (root: Store.StoriesRoot)
    (voice: Voice.Voice)
    (artist: Pictures.FaceArtist)
    (bench: Bench)
    (log: Log.Note -> unit)
    : NewMusic.Painter =
    fun idle ct ->
        task {
            let storyId = bench.Latest.Value
            // Held while its file is written, which would else make a deleted story's folder again.
            use held = Holds.hold storyId |> Option.toObj

            let next =
                (if not (isNull held) && Store.isStoryId storyId then
                     Store.load root storyId |> Result.toOption
                 else
                     None)
                |> Option.bind (
                    own root
                    >> List.filter (fun thing ->
                        (thing.Takes = 0 || bench.Again.ContainsKey((storyId, thing.Id)))
                        && not (bench.Failed.ContainsKey(relative thing.Stem (thing.Takes + 1))))
                    >> List.tryHead
                )

            match next with
            | None -> return None
            | Some thing ->
                match! artist.Answers ct with
                | Error error -> return Some(NewMusic.NotNow error)
                | Ok() ->
                    use span = Telemetry.workSpan "thing"
                    let path = relative thing.Stem (thing.Takes + 1)
                    let file = Path.Combine(Store.folder root storyId, path)
                    Directory.CreateDirectory(Path.Combine(Store.folder root storyId, folder)) |> ignore

                    let! painted =
                        Voice.parkedWhile voice ct (fun _ ->
                            task {
                                try
                                    return! artist.PaintThing file thing.Words idle ct
                                with error ->
                                    return Error error.Message
                            })

                    match painted with
                    | Ok illustration ->
                        bench.Again.TryRemove((storyId, thing.Id)) |> ignore

                        for doubt in Pictures.doubts illustration do
                            log (Log.because "a picture of a thing, with a doubt" doubt)

                        return Some NewMusic.Made
                    | Error error ->
                        span.Fail "none was made"

                        if ct.IsCancellationRequested || error.StartsWith Illustrate.noRoom then
                            return Some(NewMusic.NotNow error)
                        else
                            bench.Failed.TryAdd(path, ()) |> ignore
                            bench.Again.TryRemove((storyId, thing.Id)) |> ignore
                            return Some(NewMusic.Failed error)
        }

/// A thing with a picture of its own: where it is under the story's files, when painted, and whether one is to come.
type OwnPicture =
    { Id: string
      File: string option
      ToCome: bool }

let private pictures (root: Store.StoriesRoot) (bench: Bench) (story: Store.Story) =
    own root story
    |> List.map (fun thing ->
        let next = relative thing.Stem (thing.Takes + 1)
        let wanted = thing.Takes = 0 || bench.Again.ContainsKey((story.Header.Id, thing.Id))

        { Id = thing.Id
          File = if thing.Takes > 0 then Some(relative thing.Stem thing.Takes) else None
          ToCome = bench.Paints && wanted && not (bench.Failed.ContainsKey next) })

/// GET: the party's things that have a picture of their own. Whoever asks looks at this story, so that the rest are painted.
let list (root: Store.StoriesRoot) (bench: Bench) (id: string) : HttpHandler =
    fun next ctx ->
        match Store.load root id with
        | Ok story ->
            turnTo bench id
            json (pictures root bench story) next ctx
        | Error _ -> problem 404 "no such story" next ctx

/// POST: paint this thing again.
let again (root: Store.StoriesRoot) (bench: Bench) (id: string, thing: string) : HttpHandler =
    fun next ctx ->
        match Store.isStoryId id, Store.load root id with
        | true, Ok story when bench.Paints && own root story |> List.exists (fun one -> one.Id = thing) ->
            bench.Again.TryAdd((id, thing), ()) |> ignore
            turnTo bench id
            json (pictures root bench story) next ctx
        | _ -> problem 404 "no such thing" next ctx
