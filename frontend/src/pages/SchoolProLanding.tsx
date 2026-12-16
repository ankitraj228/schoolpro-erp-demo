import { productBrand } from "../lib/brand";
import "./schoolpro-landing.css";

export function SchoolProLanding() {
  return (
    <main className="schoolpro-landing">
      <header className="schoolpro-landing-brand">
        <img src="/favicon.svg" width="38" height="38" alt="" />
        <span>{productBrand.name}</span>
      </header>

      <div className="schoolpro-landing-hero">
        <section className="schoolpro-landing-intro">
          <h1>School management, simplified.</h1>
          <p>Manage attendance, academics, and fees in one workspace for school staff and families.</p>

          <section className="schoolpro-access">
            <span className="schoolpro-access-mark" aria-hidden="true">↗</span>
            <div>
              <h2>Open your school portal</h2>
              <p>Use the link provided by your school to sign in.</p>
            </div>
          </section>
        </section>

        <figure className="schoolpro-landing-photo">
          <img src="/showcase-campus.svg" alt="Illustration of a school campus" fetchPriority="high" />
        </figure>
      </div>
    </main>
  );
}
