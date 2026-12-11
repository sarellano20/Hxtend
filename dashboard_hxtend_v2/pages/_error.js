import React from 'react'

export default function HxtendErrorPage({ statusCode }) {
  return (
    <main className="hxtend-recovery-shell" role="alert">
      <section className="hxtend-recovery-panel">
        <div className="hxtend-recovery-mark">HXTEND</div>
        <h1>Dashboard temporarily unavailable</h1>
        <p>{statusCode ? `Server response ${statusCode}.` : 'The dashboard encountered a temporary error.'}</p>
        <button type="button" onClick={() => window.location.reload()}>Reconnect</button>
      </section>
    </main>
  )
}

HxtendErrorPage.getInitialProps = ({ res, err }) => ({
  statusCode: res?.statusCode || err?.statusCode || 500,
})
