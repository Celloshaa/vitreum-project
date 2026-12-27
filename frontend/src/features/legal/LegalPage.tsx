import { Link, useLocation } from "react-router";

type LegalSection = {
  title: string;
  paragraphs: string[];
};

const privacySections: LegalSection[] = [
  {
    title: "Google account data",
    paragraphs: [
      "When you choose Continue with Google, Vitreum receives the stable Google account identifier needed to map your Google account to your Vitreum identity, plus the email address and basic profile information Google provides with the openid, email, and profile scopes. The same sign-in flow also requests the limited calendar.app.created permission. We use this information to authenticate you, create or resolve your Vitreum user and workspace, keep you logged in to Vitreum, and provide the Calendar feature you choose to use.",
      "Vitreum does not expose Google authentication tokens to the browser and does not retain Google access or refresh tokens for sign-in-only authentication."
    ]
  },
  {
    title: "Google Calendar data",
    paragraphs: [
      "Google Calendar uses only the limited calendar.app.created permission requested during normal Google Sign-In. That permission allows Vitreum to create one secondary Google Calendar in your Google account and to see, create, change, and delete events on that app-created calendar, including event dates, times, notes, and native reminders.",
      "Vitreum does not access your primary calendar or unrelated Google Calendars, and it does not use sensitive Calendar or FreeBusy scopes. If you deny Calendar permission, Google sign-in can still succeed while Calendar remains disconnected. Vitreum configures the app-created calendar’s native Google visibility and reminder properties where the API allows it; phone notification delivery depends on your Google, device, and operating-system settings and is not verified by Vitreum."
    ]
  },
  {
    title: "How we use and share data",
    paragraphs: [
      "We use Google user data only to provide, secure, and support the Vitreum features the user chooses. We do not sell Google user data or use it for advertising. We may process data through service providers that help operate and secure Vitreum, subject to appropriate confidentiality and data-protection obligations.",
      "Vitreum handles information received from Google APIs in accordance with the Google API Services User Data Policy, including its Limited Use requirements."
    ]
  },
  {
    title: "Storage, security, and retention",
    paragraphs: [
      "Vitreum applies technical and organizational safeguards intended to protect account and product data. We retain personal data only for as long as reasonably needed to operate and secure the service, meet legitimate operational requirements, or comply with applicable obligations.",
      "Users can revoke Vitreum's Google permissions from their Google Account. Requests concerning access or deletion of Vitreum account data can be made through the user-support contact displayed on the Vitreum Google consent screen."
    ]
  },
  {
    title: "Changes to this policy",
    paragraphs: [
      "We may update this policy as Vitreum changes. If our use of Google user data changes, we will update this policy and the relevant in-product disclosures before relying on the changed use."
    ]
  }
];

const termsSections: LegalSection[] = [
  {
    title: "Using Vitreum",
    paragraphs: [
      "Vitreum provides a workspace for managing connected social accounts and related product workflows. You are responsible for the accounts you connect, the actions you authorize, and keeping your account access secure.",
      "You may use Vitreum only in compliance with applicable law and the terms and policies of services you connect to Vitreum."
    ]
  },
  {
    title: "Third-party services",
    paragraphs: [
      "Vitreum can interact with third-party services such as Google and Instagram. Those services remain governed by their own terms and policies. Availability or behavior of a third-party integration may change when that provider changes its service, API, permissions, or policies."
    ]
  },
  {
    title: "Your content and account data",
    paragraphs: [
      "You retain responsibility for content and data you provide or authorize Vitreum to process. You grant Vitreum permission to process that information only as needed to provide, secure, and support the service and the features you choose."
    ]
  },
  {
    title: "Service changes",
    paragraphs: [
      "Vitreum is under active development. Features may be added, changed, suspended, or removed as the service evolves. We will not intentionally expand Google data access beyond the permissions presented to users without the required consent and disclosures."
    ]
  },
  {
    title: "Disclaimers and responsibility",
    paragraphs: [
      "Vitreum is provided on an as-available basis. To the extent permitted by applicable law, we do not guarantee uninterrupted availability or that third-party services will remain compatible with Vitreum.",
      "Nothing in these terms limits rights or remedies that cannot be limited under applicable law."
    ]
  }
];

function LegalDocument({
  title,
  intro,
  sections
}: {
  title: string;
  intro: string;
  sections: LegalSection[];
}) {
  return (
    <main className="min-h-screen px-4 py-10 sm:px-6">
      <article className="mx-auto w-full max-w-3xl rounded-2xl border border-white/15 bg-black/30 p-6 shadow-2xl backdrop-blur sm:p-10">
        <header className="border-b border-white/10 pb-6">
          <Link className="text-sm font-semibold tracking-[0.18em] text-accent" to="/">
            VITREUM
          </Link>
          <h1 className="mt-4 text-3xl font-semibold tracking-tight">{title}</h1>
          <p className="mt-3 text-sm leading-6 text-muted-foreground">{intro}</p>
          <p className="mt-3 text-xs text-muted-foreground">Effective December 12, 2026</p>
        </header>

        <div className="space-y-8 py-8">
          {sections.map((section) => (
            <section key={section.title}>
              <h2 className="text-lg font-semibold">{section.title}</h2>
              <div className="mt-3 space-y-3 text-sm leading-7 text-foreground/80">
                {section.paragraphs.map((paragraph) => (
                  <p key={paragraph}>{paragraph}</p>
                ))}
              </div>
            </section>
          ))}
        </div>

        <footer className="flex flex-wrap gap-x-5 gap-y-2 border-t border-white/10 pt-6 text-sm text-muted-foreground">
          <Link className="hover:text-foreground" to="/">Home</Link>
          <Link className="hover:text-foreground" to="/privacy">Privacy Policy</Link>
          <Link className="hover:text-foreground" to="/terms">Terms of Service</Link>
        </footer>
      </article>
    </main>
  );
}

export default function LegalPage() {
  const { pathname } = useLocation();

  if (pathname === "/terms") {
    return (
      <LegalDocument
        intro="These terms describe the basic rules for using the Vitreum service."
        sections={termsSections}
        title="Terms of Service"
      />
    );
  }

  return (
    <LegalDocument
      intro="This policy explains how Vitreum handles personal information, including information received through Google Sign-In and the app-created Google Calendar feature."
      sections={privacySections}
      title="Privacy Policy"
    />
  );
}
