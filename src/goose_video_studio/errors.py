"""Typed boundary errors used across the production pipeline."""


class GooseVideoStudioError(RuntimeError):
    """Base error for Goose Video Studio."""


class ProviderUnavailable(GooseVideoStudioError):
    """The frozen remote provider cannot service the request."""


class FrozenModelIncompatible(GooseVideoStudioError):
    """The frozen production model/profile is incompatible with the runtime."""


class InvalidMedia(GooseVideoStudioError):
    """Input media cannot be safely or correctly processed."""


class SourceChanged(GooseVideoStudioError):
    """A selected source changed after the job manifest was created."""


class SourceTransportUnavailable(GooseVideoStudioError):
    """The qualified source transport cannot be established or maintained."""


class ModelOutputInvalid(GooseVideoStudioError):
    """A model response does not satisfy its structured contract."""


class ExternalToolFailed(GooseVideoStudioError):
    """An external tool invocation failed."""
