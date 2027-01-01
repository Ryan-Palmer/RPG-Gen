// The storyteller made as loud as other things on the same PC (#651). The voice model speaks at about -29 dB (root mean
// square), with peaks at -11; a video plays at about -14. A limiter holds the peaks: it turns the whole sound down for a
// moment, a little ahead of a peak, and does not bend the wave, which sounds like clipping (measured for Holly's voice).

/** How much louder before the limiter. */
const raise = 2.8; // 9 dB; the browser's limiter adds 3.4 dB of its own ("make-up gain")

/** What the voice goes through on its way to `to`: connect to what it gives back. */
export function louder(context: BaseAudioContext, to: AudioNode): AudioNode {
  const gain = context.createGain();
  gain.gain.value = raise;
  const limiter = context.createDynamicsCompressor();
  limiter.threshold.value = -6;
  limiter.knee.value = 0;
  limiter.ratio.value = 20;
  limiter.attack.value = 0.002;
  limiter.release.value = 0.12;
  gain.connect(limiter).connect(to);
  return gain;
}
