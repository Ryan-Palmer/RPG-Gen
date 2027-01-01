// The microphone, for push-to-talk (#45) and for recording a voice (#655): opening the one chosen in the settings,
// why it could not be opened, and a recording made into a WAV.
import { chosenDevice } from "./devices.js";

/** Open the chosen microphone, or the computer's own when none is chosen or the chosen one is gone. */
export async function openMicrophone(wanted: MediaTrackConstraints = {}): Promise<MediaStream> {
  const device = chosenDevice("microphone");
  const open = (id: string) => {
    const audio = id ? { ...wanted, deviceId: { exact: id } } : wanted;
    return navigator.mediaDevices.getUserMedia({ audio: Object.keys(audio).length ? audio : true });
  };
  try {
    return await open(device);
  } catch (error) {
    const name = (error as { name?: string } | null)?.name;
    if (device && (name === "OverconstrainedError" || name === "NotFoundError")) return open("");
    throw error;
  }
}

/** Why the microphone could not be opened, in the reader's words. */
export function refusal(error: unknown): string {
  const name = error instanceof DOMException ? error.name : "";
  if (name === "NotAllowedError" || name === "SecurityError")
    return "The book may not use your microphone. Allow it for this page in the browser, then try again.";
  if (name === "NotFoundError") return "No microphone was found.";
  return "The microphone could not be opened.";
}

export function release(stream: MediaStream): void {
  stream.getTracks().forEach((track) => track.stop());
}

/** The recording as the server takes it: `rate` samples a second, one channel, 16-bit PCM behind a 44-byte header.
 *  Nothing after `longest` seconds is kept. */
export async function toWav(blob: Blob, rate: number, longest = Infinity): Promise<ArrayBuffer> {
  // Decoding in a context of this rate resamples to it.
  const audio = await new OfflineAudioContext(1, 1, rate).decodeAudioData(await blob.arrayBuffer());
  const channels = Array.from({ length: audio.numberOfChannels }, (_, index) => audio.getChannelData(index));
  const length = Math.min(audio.length, longest * rate);
  const wav = new DataView(new ArrayBuffer(44 + length * 2));
  const ascii = (at: number, text: string) => [...text].forEach((char, index) => wav.setUint8(at + index, char.charCodeAt(0)));
  ascii(0, "RIFF");
  wav.setUint32(4, 36 + length * 2, true);
  ascii(8, "WAVE");
  ascii(12, "fmt ");
  wav.setUint32(16, 16, true);
  wav.setUint16(20, 1, true); // PCM
  wav.setUint16(22, 1, true); // mono
  wav.setUint32(24, rate, true);
  wav.setUint32(28, rate * 2, true);
  wav.setUint16(32, 2, true);
  wav.setUint16(34, 16, true);
  ascii(36, "data");
  wav.setUint32(40, length * 2, true);
  for (let index = 0; index < length; index++) {
    const mixed = channels.reduce((sum, channel) => sum + channel[index]!, 0) / channels.length;
    wav.setInt16(44 + index * 2, Math.round(Math.max(-1, Math.min(1, mixed)) * 32767), true);
  }
  return wav.buffer;
}
