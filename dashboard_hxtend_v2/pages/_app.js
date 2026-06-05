import '../styles/globals.css'
import HxtendLanguageRuntime from '../components/HxtendLanguageRuntime'

function MyApp({ Component, pageProps }) {
  return (
    <>
      <HxtendLanguageRuntime />
      <Component {...pageProps} />
    </>
  )
}

export default MyApp
