import { useEffect, useRef, useState } from 'react'
import { Layer24Regular, Location24Filled, Warning20Regular } from '@fluentui/react-icons'
import { api } from '../api'
import type { ModuleResult } from '../types'

interface MapPanelProps {
  latitude: number
  longitude: number
  radiusMiles: number
  interactive?: boolean
  onLocationChange?: (latitude: number, longitude: number) => void
  modules?: Record<string, ModuleResult>
  staticMapUrl?: string
  historicalSnapshot?: boolean
}

const moduleColors: Record<string, string> = { flood: '#2878b5', terrain: '#795548', soils: '#a66f26', water: '#1485a8', environment: '#7c4d9b', transportation: '#d06b32', jurisdiction: '#496d85', conditions: '#c05d2d', climate: '#9a6b29', seismicity: '#a24040', air_quality: '#7358a7', solar_resource: '#d49a16', wetlands: '#357d8b', land_cover: '#4d7d3d', local_context: '#2f6e58' }

export function MapPanel({ latitude, longitude, radiusMiles, interactive, onLocationChange, modules, staticMapUrl, historicalSnapshot }: MapPanelProps) {
  const mapHost = useRef<HTMLDivElement>(null)
  const mapRef = useRef<import('azure-maps-control').Map | null>(null)
  const markerRef = useRef<{ setOptions: (options: { position: [number, number] }) => void } | null>(null)
  const radiusSourceRef = useRef<import('azure-maps-control').source.DataSource | null>(null)
  const radiusLayerRef = useRef<import('azure-maps-control').layer.PolygonLayer | null>(null)
  const moduleSourcesRef = useRef(new Map<string, import('azure-maps-control').source.DataSource>())
  const modulePointLayersRef = useRef(new Map<string, import('azure-maps-control').layer.BubbleLayer>())
  const moduleLineLayersRef = useRef(new Map<string, import('azure-maps-control').layer.LineLayer>())
  const modulePolygonLayersRef = useRef(new Map<string, import('azure-maps-control').layer.PolygonLayer>())
  const onLocationChangeRef = useRef(onLocationChange)
  const currentValuesRef = useRef({ latitude, longitude, radiusMiles, radiusOpacity: 0.2 })
  const [mapStatus, setMapStatus] = useState<'loading' | 'ready' | 'temporarily_unavailable' | 'retrying'>('loading')
  const [mapAttempt, setMapAttempt] = useState(0)
  const [layersOpen, setLayersOpen] = useState(false)
  const [radiusVisible, setRadiusVisible] = useState(true)
  const [radiusOpacity, setRadiusOpacity] = useState(0.2)
  const [moduleOpacity, setModuleOpacity] = useState(0.82)
  const [moduleVisibility, setModuleVisibility] = useState<Record<string, boolean>>({})
  const clientId = import.meta.env.VITE_AZURE_MAPS_CLIENT_ID as string | undefined
  onLocationChangeRef.current = onLocationChange
  currentValuesRef.current = { latitude, longitude, radiusMiles, radiusOpacity }

  useEffect(() => {
    if (historicalSnapshot || !clientId || !mapHost.current || mapRef.current) return
    let disposed = false
    let failed = false
    let createdMap: import('azure-maps-control').Map | null = null
    setMapStatus(mapAttempt > 0 ? 'retrying' : 'loading')
    const clearMapReferences = () => {
      mapRef.current = null
      radiusSourceRef.current = null
      radiusLayerRef.current = null
      markerRef.current = null
    }
    const markUnavailable = () => {
      if (disposed || failed) return
      failed = true
      window.clearTimeout(initializationTimeout)
      createdMap?.dispose()
      createdMap = null
      clearMapReferences()
      setMapStatus('temporarily_unavailable')
    }
    const initializationTimeout = window.setTimeout(markUnavailable, 12_000)
    const moduleSources = moduleSourcesRef.current
    const modulePointLayers = modulePointLayersRef.current
    const moduleLineLayers = moduleLineLayersRef.current
    const modulePolygonLayers = modulePolygonLayersRef.current
    void Promise.all([import('azure-maps-control'), import('azure-maps-control/dist/atlas.min.css')]).then(([atlas]) => {
      if (disposed || !mapHost.current) return
      const initial = currentValuesRef.current
      const map = new atlas.Map(mapHost.current, {
        center: [initial.longitude, initial.latitude], zoom: 11, style: 'road_shaded_relief', language: 'en-US',
        authOptions: {
          authType: atlas.AuthenticationType.anonymous,
          clientId,
          getToken: (resolve: (token: string) => void, reject: (error: Error) => void) => {
            api.getMapToken().then(data => resolve(data.token)).catch(error => {
              markUnavailable()
              reject(error instanceof Error ? error : new Error('Map authorization failed.'))
            })
          },
        },
      })
      createdMap = map
      map.events.add('ready', () => {
        if (disposed || failed) return
        window.clearTimeout(initializationTimeout)
        const radiusSource = new atlas.source.DataSource('screening-radius')
        map.sources.add(radiusSource)
        radiusSource.add(new atlas.data.Polygon([atlas.math.getRegularPolygonPath([initial.longitude, initial.latitude], initial.radiusMiles, 72, 'miles')]))
        const radiusLayer = new atlas.layer.PolygonLayer(radiusSource, 'screening-radius-layer', {
          fillColor: '#99cf35', fillOpacity: initial.radiusOpacity, strokeColor: '#124734', strokeWidth: 2,
        })
        map.layers.add(radiusLayer)
        const marker = new atlas.HtmlMarker({ position: [initial.longitude, initial.latitude], color: '#124734' })
        map.markers.add(marker)
        radiusSourceRef.current = radiusSource
        radiusLayerRef.current = radiusLayer
        markerRef.current = marker
        setMapStatus('ready')
      })
      map.events.add('error', markUnavailable)
      if (interactive) {
        map.events.add('click', event => { if (event.position) onLocationChangeRef.current?.(event.position[1], event.position[0]) })
      }
      mapRef.current = map
    }).catch(markUnavailable)
    return () => { disposed = true; window.clearTimeout(initializationTimeout); createdMap?.dispose(); clearMapReferences(); moduleSources.clear(); modulePointLayers.clear(); moduleLineLayers.clear(); modulePolygonLayers.clear() }
  }, [clientId, historicalSnapshot, interactive, mapAttempt])

  useEffect(() => {
    if (mapStatus !== 'ready' || !mapRef.current) return
    mapRef.current.setCamera({ center: [longitude, latitude] })
    markerRef.current?.setOptions({ position: [longitude, latitude] })
    void import('azure-maps-control').then(atlas => radiusSourceRef.current?.setShapes([
      new atlas.data.Polygon([atlas.math.getRegularPolygonPath([longitude, latitude], radiusMiles, 72, 'miles')]),
    ]))
  }, [latitude, longitude, radiusMiles, mapStatus])

  useEffect(() => {
    radiusLayerRef.current?.setOptions({ visible: radiusVisible, fillOpacity: radiusOpacity })
  }, [radiusOpacity, radiusVisible])

  useEffect(() => {
    if (mapStatus !== 'ready' || !mapRef.current || !modules) return
    let cancelled = false
    void import('azure-maps-control').then(atlas => {
      if (cancelled || !mapRef.current) return
      const map = mapRef.current
      for (const [moduleKey, module] of Object.entries(modules)) {
        let source = moduleSourcesRef.current.get(moduleKey)
        if (!source) {
          source = new atlas.source.DataSource(`module-${moduleKey}`)
          map.sources.add(source)
          moduleSourcesRef.current.set(moduleKey, source)
        }
        type AtlasGeometry = import('azure-maps-control').data.Geometry
        type AtlasFeature = import('azure-maps-control').data.Feature<AtlasGeometry, Record<string, string>>
        type AtlasPosition = import('azure-maps-control').data.Position
        const shapes: AtlasFeature[] = []
        for (const observation of module.observations) {
          const properties = { module: moduleKey, label: observation.label, value: observation.value, unit: observation.unit ?? '' }
          let geometry: AtlasGeometry | undefined
          if (observation.geometry?.type === 'Point' && Array.isArray(observation.geometry.coordinates)) geometry = new atlas.data.Point(observation.geometry.coordinates as AtlasPosition)
          if (observation.geometry?.type === 'Polygon' && Array.isArray(observation.geometry.coordinates)) geometry = new atlas.data.Polygon(observation.geometry.coordinates as AtlasPosition[][])
          if (observation.geometry?.type === 'MultiLineString' && Array.isArray(observation.geometry.coordinates)) geometry = new atlas.data.MultiLineString(observation.geometry.coordinates as AtlasPosition[][])
          if (!geometry && observation.latitude != null && observation.longitude != null) geometry = new atlas.data.Point([observation.longitude, observation.latitude])
          if (geometry) shapes.push(new atlas.data.Feature(geometry, properties))
        }
        source.setShapes(shapes)
        if (!modulePointLayersRef.current.has(moduleKey)) {
          const pointLayer = new atlas.layer.BubbleLayer(source, `module-${moduleKey}-points`, {
            color: moduleColors[moduleKey] ?? '#3b7562', radius: 7, strokeColor: '#ffffff', strokeWidth: 2,
            opacity: moduleOpacity, visible: moduleVisibility[moduleKey] !== false,
          })
          const lineLayer = new atlas.layer.LineLayer(source, `module-${moduleKey}-lines`, {
            strokeColor: moduleColors[moduleKey] ?? '#3b7562', strokeWidth: 3,
            strokeOpacity: moduleOpacity, visible: moduleVisibility[moduleKey] !== false,
          })
          const polygonLayer = new atlas.layer.PolygonLayer(source, `module-${moduleKey}-polygons`, {
            fillColor: moduleColors[moduleKey] ?? '#3b7562', fillOpacity: moduleOpacity * 0.35,
            strokeColor: moduleColors[moduleKey] ?? '#3b7562', strokeWidth: 2, visible: moduleVisibility[moduleKey] !== false,
          })
          map.layers.add([polygonLayer, lineLayer, pointLayer])
          const showPopup = (event: import('azure-maps-control').MapMouseEvent) => {
            const shape = event.shapes?.[0]
            if (!(shape instanceof atlas.Shape) || !event.position) return
            const properties = shape.getProperties() as { module?: string; label?: string; value?: string; unit?: string }
            const content = document.createElement('div')
            content.className = 'map-popup-content'
            const title = document.createElement('strong'); title.textContent = properties.label ?? properties.module ?? 'Observation'
            const value = document.createElement('span'); value.textContent = `${properties.value ?? ''}${properties.unit ? ` ${properties.unit}` : ''}`
            content.append(title, value)
            new atlas.Popup({ position: event.position, content, closeButton: true }).open(map)
          }
          map.events.add('click', pointLayer, showPopup)
          map.events.add('click', lineLayer, showPopup)
          map.events.add('click', polygonLayer, showPopup)
          modulePointLayersRef.current.set(moduleKey, pointLayer)
          moduleLineLayersRef.current.set(moduleKey, lineLayer)
          modulePolygonLayersRef.current.set(moduleKey, polygonLayer)
        }
      }
    })
    return () => { cancelled = true }
  }, [mapStatus, moduleOpacity, moduleVisibility, modules])

  useEffect(() => {
    for (const [key, layer] of modulePointLayersRef.current) layer.setOptions({ visible: moduleVisibility[key] !== false, opacity: moduleOpacity })
    for (const [key, layer] of moduleLineLayersRef.current) layer.setOptions({ visible: moduleVisibility[key] !== false, strokeOpacity: moduleOpacity })
    for (const [key, layer] of modulePolygonLayersRef.current) layer.setOptions({ visible: moduleVisibility[key] !== false, fillOpacity: moduleOpacity * 0.35 })
  }, [moduleOpacity, moduleVisibility])

  const liveMapUnavailable = !historicalSnapshot && (!clientId || mapStatus === 'temporarily_unavailable')
  const mapBusy = !historicalSnapshot && Boolean(clientId) && (mapStatus === 'loading' || mapStatus === 'retrying')

  return <div className="map-panel" aria-busy={mapBusy}>
    {historicalSnapshot
      ? staticMapUrl
        ? <img className="static-report-map" src={staticMapUrl} alt={`Historical site map centered at ${latitude.toFixed(5)}, ${longitude.toFixed(5)}`} />
        : <FallbackMap latitude={latitude} longitude={longitude} />
      : liveMapUnavailable
        ? <FallbackMap latitude={latitude} longitude={longitude} />
        : <div ref={mapHost} className="azure-map" aria-label="Interactive site map" />}
    {mapBusy && <div className="map-loading" role="status" aria-live="polite"><span />{mapStatus === 'retrying' ? 'Retrying map…' : 'Loading map…'}</div>}
    <div className="map-tools">{!historicalSnapshot && mapStatus === 'ready' && <button type="button" aria-expanded={layersOpen} onClick={() => setLayersOpen(value => !value)}><Layer24Regular /> Layers</button>}<span>{radiusMiles} mi radius</span></div>
    {!historicalSnapshot && layersOpen && <div className="layer-panel"><label><input type="checkbox" checked={radiusVisible} onChange={event => setRadiusVisible(event.target.checked)}/> Screening radius</label>{modules && Object.entries(modules).map(([key, module]) => { const count = module.observations.filter(item => item.geometry || item.latitude != null && item.longitude != null).length; return count > 0 && <label key={key}><input type="checkbox" checked={moduleVisibility[key] !== false} onChange={event => setModuleVisibility(value => ({ ...value, [key]: event.target.checked }))}/><i className="layer-swatch" style={{ background: moduleColors[key] ?? '#3b7562' }}/>{key.replaceAll('_', ' ')} ({count})</label> })}<label><span>Radius opacity</span><input aria-label="Screening radius opacity" type="range" min="0.05" max="0.7" step="0.05" value={radiusOpacity} onChange={event => setRadiusOpacity(Number(event.target.value))}/></label>{modules && <label><span>Observation opacity</span><input aria-label="Observation layer opacity" type="range" min="0.2" max="1" step="0.1" value={moduleOpacity} onChange={event => setModuleOpacity(Number(event.target.value))}/></label>}</div>}
    {historicalSnapshot && <div className="map-config-note"><Warning20Regular /> Historical map saved with this report snapshot</div>}
    {!historicalSnapshot && !clientId && <div className="map-config-note"><Warning20Regular /> Add Azure Maps configuration for live basemap</div>}
    {!historicalSnapshot && clientId && mapStatus === 'temporarily_unavailable' && <div className="map-failure" role="alert"><Warning20Regular /><span><strong>Map temporarily unavailable</strong> The selected coordinates and radius are still shown.</span><button type="button" onClick={() => { setMapStatus('retrying'); setMapAttempt(value => value + 1) }}>Retry map</button></div>}
  </div>
}

function FallbackMap({ latitude, longitude }: { latitude: number; longitude: number }) {
  return <div className="fallback-map" role="img" aria-label={`Map preview centered at ${latitude.toFixed(5)}, ${longitude.toFixed(5)}`}>
    <svg viewBox="0 0 800 520" preserveAspectRatio="none" aria-hidden>
      <rect width="800" height="520" fill="#e8efe9" />
      <path d="M-20 420 C120 330 160 350 280 280 S480 190 830 85" fill="none" stroke="#fff" strokeWidth="28" />
      <path d="M-20 420 C120 330 160 350 280 280 S480 190 830 85" fill="none" stroke="#cad5ce" strokeWidth="2" />
      <path d="M70-20 C180 105 210 155 285 540M540-20 C520 120 620 260 700 540" fill="none" stroke="#fff" strokeWidth="13" />
      <path d="M70-20 C180 105 210 155 285 540M540-20 C520 120 620 260 700 540" fill="none" stroke="#d5dfd9" strokeWidth="1.5" />
      <path d="M0 180 C190 130 350 195 470 155S660 110 800 145" fill="none" stroke="#8bc8dc" strokeWidth="8" opacity=".8" />
      <g fill="#dce6df" stroke="#cad6ce"><path d="m370 245 80-48 62 42-18 82-88 14Z"/><path d="m110 195 76-30 44 48-30 70-84-12Z"/><path d="m580 315 105-35 43 74-50 72-90-20Z"/></g>
    </svg>
    <span className="radius-ring" /><span className="map-marker"><Location24Filled /></span>
    <span className="coordinate-chip">{latitude.toFixed(5)}, {longitude.toFixed(5)}</span>
  </div>
}
