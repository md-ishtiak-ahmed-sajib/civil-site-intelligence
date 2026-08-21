import { useMemo, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router-dom'
import { Button, Field, Input, Select, Spinner } from '@fluentui/react-components'
import { Location24Regular, Navigation24Regular, Search24Regular, ShieldCheckmark24Regular } from '@fluentui/react-icons'
import { api, ApiError } from '../api'
import { MapPanel } from '../components/MapPanel'
import { useOnlineStatus } from '../hooks/useOnlineStatus'

const samples = [
  { label: 'Houston, TX', latitude: 29.7604, longitude: -95.3698 },
  { label: 'Denver, CO', latitude: 39.7392, longitude: -104.9903 },
  { label: 'Norfolk, VA', latitude: 36.8508, longitude: -76.2859 },
]
const radii = [0.25, 0.5, 1, 2, 5]

export function NewReportPage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const projects = useQuery({ queryKey: ['projects'], queryFn: api.listProjects })
  const [latitude, setLatitude] = useState(29.7604)
  const [longitude, setLongitude] = useState(-95.3698)
  const [radius, setRadius] = useState(1)
  const [label, setLabel] = useState('Downtown Houston screening site')
  const [projectId, setProjectId] = useState('')
  const [error, setError] = useState('')
  const isOnline = useOnlineStatus()
  const search = useMutation({ mutationFn: api.searchLocations, onError: () => setError('Address search is unavailable. You can still enter coordinates or place the map pin.') })
  const reverse = useMutation({ mutationFn: ({ latitude, longitude }: { latitude: number; longitude: number }) => api.reverseLocation(latitude, longitude), onSuccess: result => setLabel(result.label) })
  const create = useMutation({
    mutationFn: api.createReport,
    onSuccess: report => {
      void queryClient.invalidateQueries({ queryKey: ['reports'] })
      void queryClient.invalidateQueries({ queryKey: ['usage'] })
      navigate(`/app/report/${report.id}`)
    },
    onError: value => setError(value instanceof ApiError ? value.message : 'The report could not be started.'),
  })
  const valid = useMemo(() => Number.isFinite(latitude) && Number.isFinite(longitude) && !create.isPending, [latitude, longitude, create.isPending])
  const chooseSample = (sample: typeof samples[number]) => { setLatitude(sample.latitude); setLongitude(sample.longitude); setLabel(sample.label) }
  const runSearch = () => { setError(''); if (label.trim()) search.mutate(label.trim()) }
  const selectLocation = (result: { label: string; latitude: number; longitude: number }) => { setLabel(result.label); setLatitude(result.latitude); setLongitude(result.longitude); search.reset() }
  const movePin = (latitude: number, longitude: number) => { setLatitude(latitude); setLongitude(longitude); if (isOnline) reverse.mutate({ latitude, longitude }) }
  return <div className="new-report-layout">
    <section className="form-panel">
      <span className="section-kicker">NEW SITE REPORT</span><h1>Define the screening area</h1><p className="page-intro">Choose a U.S. site point and radius. The saved coordinates become an immutable source snapshot.</p>
      <div className="step-label"><span>1</span><div><strong>Site location</strong><small>WGS84 decimal degrees</small></div></div>
      <Field label="U.S. address or place" hint="Search with Azure Maps, enter coordinates directly, or select the map."><div className="address-search-row"><Input value={label} onChange={(_, data) => setLabel(data.value)} onKeyDown={event => { if (event.key === 'Enter') { event.preventDefault(); runSearch() } }} contentBefore={<Location24Regular />} /><Button aria-label="Search address" icon={search.isPending ? <Spinner size="tiny"/> : <Search24Regular/>} onClick={runSearch} disabled={!isOnline || !label.trim()}>Search</Button></div></Field>
      {search.data && <div className="address-results" role="listbox" aria-label="Address matches">{search.data.length === 0 ? <p>No U.S. address matches were returned.</p> : search.data.map(result => <button type="button" role="option" aria-selected="false" key={`${result.longitude}-${result.latitude}`} onClick={() => selectLocation(result)}><strong>{result.label}</strong><span>{result.latitude.toFixed(6)}, {result.longitude.toFixed(6)}{result.confidence ? ` · ${result.confidence} confidence` : ''}</span></button>)}</div>}
      <div className="coordinate-grid">
        <Field label="Latitude"><Input type="number" step="0.000001" value={String(latitude)} onChange={(_, data) => setLatitude(Number(data.value))} /></Field>
        <Field label="Longitude"><Input type="number" step="0.000001" value={String(longitude)} onChange={(_, data) => setLongitude(Number(data.value))} /></Field>
      </div>
      <div className="sample-row"><span>Try a sample:</span>{samples.map(sample => <button key={sample.label} onClick={() => chooseSample(sample)}>{sample.label}</button>)}</div>
      <div className="step-label"><span>2</span><div><strong>Screening radius</strong><small>Applied independently to relevant providers</small></div></div>
      <div className="radius-picker">{radii.map(value => <button key={value} className={radius === value ? 'selected' : ''} onClick={() => setRadius(value)}>{value}<small>mi</small></button>)}</div>
      <div className="step-label"><span>3</span><div><strong>Project</strong><small>Optional organization for the report</small></div></div>
      <Field label="Save to project">
        <Select value={projectId} onChange={(_, data) => setProjectId(data.value)}>
          <option value="">Quick reports</option>{projects.data?.map(project => <option key={project.id} value={project.id}>{project.name}</option>)}
        </Select>
      </Field>
      <div className="screening-note"><ShieldCheckmark24Regular /><div><strong>Preliminary screening boundary</strong><p>Results do not replace surveys, design, environmental due diligence, flood determinations, or professional judgment.</p></div></div>
      {error && <div className="form-error" role="alert">{error}</div>}
      <Button appearance="primary" size="large" disabled={!valid || !isOnline} onClick={() => create.mutate({ projectId: projectId || undefined, latitude, longitude, radiusMiles: radius, normalizedAddress: label.trim() || undefined })}>
        {create.isPending ? <Spinner size="tiny" /> : <Navigation24Regular />} Generate site report
      </Button>
      {!isOnline && <p className="offline-help">Connect to the internet to run a new screening.</p>}
    </section>
    <section className="map-workbench"><MapPanel latitude={latitude} longitude={longitude} radiusMiles={radius} interactive onLocationChange={movePin} /><div className="map-caption"><strong>Selected point</strong><span>{latitude.toFixed(6)}, {longitude.toFixed(6)}</span><small>EPSG:4326 · WGS84{reverse.isPending ? ' · Resolving address…' : ''}</small></div></section>
  </div>
}
