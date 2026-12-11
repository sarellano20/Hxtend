import React from 'react'
import '../styles/globals.css'
import HxtendLanguageRuntime from '../components/HxtendLanguageRuntime'

class ClientErrorBoundary extends React.Component {
  state = { error: null }

  componentDidMount() {
    window.addEventListener('error', this.handleGlobalError)
    window.addEventListener('unhandledrejection', this.handleUnhandledRejection)
  }

  componentWillUnmount() {
    window.removeEventListener('error', this.handleGlobalError)
    window.removeEventListener('unhandledrejection', this.handleUnhandledRejection)
  }

  static getDerivedStateFromError(error) {
    return { error }
  }

  componentDidCatch(error, info) {
    console.error('[HXTEND] Dashboard render error:', error, info)
  }

  handleGlobalError = (event) => {
    if (!event?.error && event?.target && event.target !== window) return
    const error = event?.error || new Error(event?.message || 'Unexpected dashboard error')
    console.error('[HXTEND] Dashboard global error:', error)
    this.setState({ error })
  }

  handleUnhandledRejection = (event) => {
    const reason = event?.reason instanceof Error
      ? event.reason
      : new Error(String(event?.reason || 'Unexpected dashboard rejection'))
    console.error('[HXTEND] Dashboard unhandled rejection:', reason)
    this.setState({ error: reason })
  }

  handleReload = () => {
    if (typeof window !== 'undefined') window.location.reload()
  }

  render() {
    if (!this.state.error) return this.props.children

    return (
      <main className="hxtend-recovery-shell" role="alert">
        <section className="hxtend-recovery-panel">
          <div className="hxtend-recovery-mark">HXTEND</div>
          <h1>Dashboard temporarily unavailable</h1>
          <p>The interface is still active. Reload the dashboard to reconnect.</p>
          <button type="button" onClick={this.handleReload}>Reconnect</button>
        </section>
      </main>
    )
  }
}

function MyApp({ Component, pageProps }) {
  return (
    <ClientErrorBoundary>
      <HxtendLanguageRuntime />
      <Component {...pageProps} />
    </ClientErrorBoundary>
  )
}

export default MyApp
