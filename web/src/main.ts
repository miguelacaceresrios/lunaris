import { mount } from 'svelte'
import '@fontsource/instrument-serif/latin-400.css'
import '@fontsource/instrument-serif/latin-400-italic.css'
import './app.css'
import App from './App.svelte'

mount(App, { target: document.getElementById('app')! })
