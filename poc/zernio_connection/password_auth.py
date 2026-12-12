from __future__ import annotations

from argon2 import PasswordHasher
from argon2.exceptions import InvalidHashError, VerificationError
import secrets


# Use argon2-cffi's maintained recommended Argon2id parameters rather than
# inventing local memory/time/parallelism values in the acceptance PoC.
_hasher = PasswordHasher()
_dummy_hash = _hasher.hash(secrets.token_urlsafe())


def hash_password(password: str) -> str:
    return _hasher.hash(password)


def verify_password(password_hash: str | None, password: str) -> bool:
    candidate = password_hash or _dummy_hash
    try:
        verified = bool(_hasher.verify(candidate, password))
    except (VerificationError, InvalidHashError):
        return False
    return verified if password_hash else False


def password_needs_rehash(password_hash: str) -> bool:
    try:
        return _hasher.check_needs_rehash(password_hash)
    except InvalidHashError:
        return True
