/// ACE-Step 1.5 XL (sft), on trial against v1 for the music library (#47, docs/design/music.md section 5). Two takes a
/// mood, each with its own instruments, tempo and key.
module RPGGen.Engine.MusicXl

open RPGGen.Core.MusicMoods
open RPGGen.Engine.Comfy

/// What one take is asked for. Tempo and key have their own inputs, so the words do not repeat them.
type Score =
    { Words: string; Bpm: int; Key: string }

/// A mood's two takes: the same feeling, other instruments. Never a named artist or piece.
let scores (mood: MusicMood) : Score list =
    let score bpm key words = { Words = words; Bpm = bpm; Key = key }

    match mood with
    | Calm ->
        [ score 70 "G major" "A calm, warm piece: soft lute arpeggios, a gentle wooden flute melody and light harp."
          score 66 "D major" "A calm, homely piece: fingerpicked cittern, a low recorder and a quiet hurdy-gurdy drone." ]
    | Mystery ->
        [ score 65 "E minor" "A curious, sparse piece: celesta, soft bells and low strings, with long silences."
          score 60 "B minor" "A strange, hushed piece: hammered dulcimer, a breathy alto flute and bowed glass." ]
    | Tension ->
        [ score 60 "D minor" "A quiet, uneasy piece: a low cello drone, muted plucked strings and a distant frame drum."
          score
              72
              "C minor"
              "A wary, watchful piece: pizzicato double bass, bass clarinet and soft, irregular wood knocks." ]
    | Peril ->
        [ score 120 "C minor" "An urgent, anxious piece: driving staccato strings, hand drums and low brass."
          score 128 "F minor" "A breathless chase: a fast hurdy-gurdy ostinato, deep frame drums and stabbing cellos." ]
    | Battle ->
        [ score 140 "D minor" "A fierce, heroic battle piece: pounding war drums, full brass and fast strings."
          score
              132
              "G minor"
              "A savage battle piece: massed low drums, war horns, bagpipe drone and hard, sawing fiddles." ]
    | Sorrow ->
        [ score 55 "A minor" "A sorrowful, lonely piece: a tender solo cello over slow piano and soft strings."
          score 58 "F# minor" "A grieving, still piece: a solo viola da gamba, sparse harp and a faint low whistle." ]
    | Triumph ->
        [ score 110 "D major" "A joyful, triumphant folk dance: bright horns, strings and tambourine."
          score 116 "G major" "A proud, festive piece: fiddles, shawms, bodhran and ringing bells." ]

/// ComfyUI's own template (audio_ace_step1_5_xl_sft) at its settings, with our words, no singer, and the 1.7B model in
/// place of the 4B one to write the audio codes. It saves MP3 as v1 does, so the two arms differ in the music alone.
let graph (score: Score) (seed: uint64) (seconds: int) : Graph =
    [ node
          "model"
          "UNETLoader"
          [ "unet_name", Text "acestep_v1.5_xl_sft_bf16.safetensors"; "weight_dtype", Text "default" ]
      node "sampling" "ModelSamplingAuraFlow" [ "model", link "model"; "shift", Number 3.0 ]
      node
          "encoder"
          "DualCLIPLoader"
          [ "clip_name1", Text "qwen_0.6b_ace15.safetensors"
            "clip_name2", Text "qwen_1.7b_ace15.safetensors"
            "type", Text "ace"
            "device", Text "default" ]
      node "vae" "VAELoader" [ "vae_name", Text "ace_1.5_vae.safetensors" ]
      node
          "words"
          "TextEncodeAceStepAudio1.5"
          [ "clip", link "encoder"
            "tags", Text $"Instrumental medieval fantasy background score on acoustic instruments. {score.Words}"
            "lyrics", Text "[Instrumental]"
            "seed", Seed seed
            "bpm", Whole(int64 score.Bpm)
            "duration", Number(float seconds)
            "timesignature", Text "4"
            "language", Text "unknown"
            "keyscale", Text score.Key
            "generate_audio_codes", Flag true
            "cfg_scale", Number 2.0
            "temperature", Number 0.85
            "top_p", Number 1.0
            "top_k", Whole 0L
            "min_p", Number 0.0 ]
      node "nothing" "ConditioningZeroOut" [ "conditioning", link "words" ]
      node "empty" "EmptyAceStep1.5LatentAudio" [ "seconds", Number(float seconds); "batch_size", Whole 1L ]
      node
          "sampler"
          "KSampler"
          [ "model", link "sampling"
            "seed", Seed seed
            "steps", Whole 50L
            "cfg", Number 7.0
            "sampler_name", Text "euler"
            "scheduler", Text "simple"
            "positive", link "words"
            "negative", link "nothing"
            "latent_image", link "empty"
            "denoise", Number 1.0 ]
      node "decode" "VAEDecodeAudio" [ "samples", link "sampler"; "vae", link "vae" ]
      node
          "save"
          "SaveAudioMP3"
          [ "audio", link "decode"; "filename_prefix", Text "rpggen-music"; "quality", Text "V0" ] ]
