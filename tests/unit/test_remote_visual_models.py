from __future__ import annotations

from goose_video_studio.media.faces import _detection_source as yunet_source
from goose_video_studio.media.shots import _detection_source as transnet_source
from goose_video_studio.retrieval.embed import _embedding_source as siglip_source
from goose_video_studio.retrieval.embed import (
    _remote_path_embedding_source as siglip_remote_paths_source,
)


def test_remote_visual_scripts_are_syntactically_valid() -> None:
    compile(
        transnet_source("/content/input.mp4"),
        "<transnet-remote>",
        "exec",
    )
    compile(
        yunet_source("/content/frames.zip", ["000000.jpg"]),
        "<yunet-remote>",
        "exec",
    )
    compile(
        siglip_source(
            "/content/images.zip",
            "/content/embeddings.npy",
            ["000000.jpg"],
        ),
        "<siglip-remote>",
        "exec",
    )
    compile(
        siglip_remote_paths_source(
            "/content/embeddings.npy",
            ["/content/gvs/frames/1.jpg"],
        ),
        "<siglip-remote-paths>",
        "exec",
    )


def test_remote_visual_scripts_pin_selected_specialists() -> None:
    transnet = transnet_source("/content/input.mp4")
    yunet = yunet_source("/content/frames.zip", ["000000.jpg"])
    siglip = siglip_source(
        "/content/images.zip",
        "/content/embeddings.npy",
        ["000000.jpg"],
    )

    assert 'TransNetV2(device="cuda")' in transnet
    assert "8f2383e4dd3cfbb4553ea8718107fc0423210dc964f9f4280604804ed2552fa4" in yunet
    assert "timm/ViT-SO400M-16-SigLIP2-384" in siglip
    assert "fec784dabb3081a5f101fc74eefaf9d1ed08237b" in siglip
