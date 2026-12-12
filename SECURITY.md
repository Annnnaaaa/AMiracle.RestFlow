# Security policy

## Supported versions

Security fixes go into the latest released minor version of every `AMiracle.RestFlow*` package. Upgrade to the newest release to receive them.

## Reporting a vulnerability

**Please do not open a public issue for a security problem.**

Report it privately through GitHub: open the repository's **Security** tab and choose **Report a vulnerability**. Only the maintainers can see the report.

Please include:

- the affected package(s) and version(s);
- what an attacker could do, and under which conditions;
- a minimal reproduction, if you have one.

You can expect an acknowledgement within a few days. Once a fix is ready it is released, and the advisory is published with credit to you unless you prefer to stay anonymous.

## Scope

RestFlow sends HTTP requests on your behalf and handles credentials — OAuth client secrets, MSAL configuration, API keys and bearer tokens. Reports about credential leakage (into logs, exceptions, query strings or redirects), request smuggling or header injection, and unsafe deserialization are especially welcome.
