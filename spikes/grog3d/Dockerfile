# grog3d spike (#127): facebook/grog3d in a Linux container.
#
# The GitHub repo (facebookresearch/grog3d) is not public yet (404, 10 Dec), so this image
# uses the prebuilt CUDA wheels from the official demo Space (huggingface.co/spaces/facebook/grog3d,
# pinned revision below) and that Space's pinned pip list. The Space runs Python 3.12,
# torch 2.8.0 + cu128. Weights are not in the image: mount them at /weights.
#
# Build: docker build -t rpggen-grog3d:0.1 spikes/grog3d
FROM nvidia/cuda:12.8.1-runtime-ubuntu24.04

ARG SPACE_REV=84e7b888f338b235b959ed1c2e84638a9f7f84f1
ENV DEBIAN_FRONTEND=noninteractive \
    PIP_NO_CACHE_DIR=1 \
    PYTHONUNBUFFERED=1 \
    VIRTUAL_ENV=/opt/venv \
    PATH=/opt/venv/bin:$PATH \
    GROG3D_WEIGHTS=/weights

RUN apt-get update \
 && apt-get install -y --no-install-recommends python3.12 python3.12-venv python3.12-dev \
      curl ca-certificates libgomp1 libglib2.0-0 gcc xz-utils \
 && rm -rf /var/lib/apt/lists/* \
 && python3.12 -m venv /opt/venv

# The Space's requirements.txt (pins of the tested environment).
RUN pip install --extra-index-url https://download.pytorch.org/whl/cu128 \
      torch==2.8.0 torchvision==0.23.0 xformers==0.0.32.post2 triton==3.4.0 \
      transformers==4.57.1 numpy==1.26.4 scipy==1.17.1 pillow==11.3.0 safetensors==0.8.0 \
      trimesh==5.2.2 einops==0.8.2 opencv-python-headless==4.11.0.86 tqdm==4.70.1 \
      filelock==4.3.1 packaging==26.3 psutil==7.2.2

# The Space's compiled wheels (cp312, linux_x86_64), installed with --no-deps as the Space does.
WORKDIR /opt/wheels
RUN for w in cumesh-0.0.1 flash_attn-2.8.2 flex_gemm-0.0.1 grog3d-0.1.0 nvdiffrast-0.3.3 trellis2_cuda-1.0.0; do \
      curl -fsSL -o ${w}-cp312-cp312-linux_x86_64.whl \
        "https://huggingface.co/spaces/facebook/grog3d/resolve/${SPACE_REV}/wheels/${w}-cp312-cp312-linux_x86_64.whl"; \
    done \
 && curl -fsSL -o vggt_omega-0.0.1-py3-none-any.whl \
      "https://huggingface.co/spaces/facebook/grog3d/resolve/${SPACE_REV}/wheels/vggt_omega-0.0.1-py3-none-any.whl" \
 && pip install --no-deps ./*.whl \
 && rm -f ./*.whl

# The Space's kernel cache (flex_gemm autotune JSON, Triton compile cache), tuned on its
# Blackwell GPU (sm_120). run_capped.py seeds /cache from it on first use; mount /cache to keep
# kernels tuned on this GPU between runs.
RUN mkdir -p /opt/kernel_seed \
 && curl -fsSL -o /opt/kernel_seed/autotune_cache.json \
      "https://huggingface.co/spaces/facebook/grog3d/resolve/${SPACE_REV}/kernel_cache/autotune_cache.json" \
 && curl -fsSL -o /opt/kernel_seed/triton.tar.xz \
      "https://huggingface.co/spaces/facebook/grog3d/resolve/${SPACE_REV}/kernel_cache/triton.tar.xz"
ENV TRITON_CACHE_DIR=/cache/triton

WORKDIR /work
COPY run_capped.py /opt/run_capped.py
ENTRYPOINT ["python", "/opt/run_capped.py"]
