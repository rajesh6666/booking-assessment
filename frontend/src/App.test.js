import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import App from './App.vue'

const rooms = [
  { id: 1, name: 'Room A', capacity: 4 },
  { id: 2, name: 'Room B', capacity: 8 },
  { id: 3, name: 'Room C', capacity: 12 },
]
const existing = {
  id: 1,
  roomId: 1,
  bookerName: 'Alice',
  startUtc: '2030-01-15T10:00:00Z',
  endUtc: '2030-01-15T11:00:00Z',
  createdAtUtc: '2030-01-01T00:00:00Z',
  cancelledAtUtc: null,
}

const json = (status, body) => Promise.resolve(new Response(JSON.stringify(body), { status }))

describe('App', () => {
  let fetchMock

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2030-01-15T08:00:00Z'))
    fetchMock = vi.fn((url, options = {}) => {
      if (url === '/api/rooms') return json(200, rooms)
      if (url.startsWith('/api/bookings?date=')) return json(200, [existing])
      if (url === '/api/bookings' && options.method === 'POST')
        return json(409, {
          status: 409,
          title: 'Room already booked',
          detail: 'Room A is already booked from 10:00 to 11:00 UTC by Alice.',
        })
      throw new Error(`Unexpected request ${options.method ?? 'GET'} ${url}`)
    })
    vi.stubGlobal('fetch', fetchMock)
  })

  afterEach(() => {
    vi.useRealTimers()
    vi.unstubAllGlobals()
  })

  it('submits an overlapping booking and shows the conflict message', async () => {
    const wrapper = mount(App)
    await flushPromises()

    expect(wrapper.get('[data-test="room-1"]').text()).toContain('10:00 to 11:00 UTC')

    await wrapper.get('[data-test="room"]').setValue(1)
    await wrapper.get('[data-test="name"]').setValue('Bob')
    await wrapper.get('[data-test="start"]').setValue('10:30')
    await wrapper.get('[data-test="end"]').setValue('11:30')
    await wrapper.get('form').trigger('submit')
    await flushPromises()

    const post = fetchMock.mock.calls.find(([, o]) => o?.method === 'POST')
    expect(JSON.parse(post[1].body)).toEqual({
      roomId: 1,
      bookerName: 'Bob',
      startUtc: '2030-01-15T10:30:00Z',
      endUtc: '2030-01-15T11:30:00Z',
    })
    expect(wrapper.get('[data-test="message"]').text()).toBe(
      'Room A is already booked from 10:00 to 11:00 UTC by Alice.',
    )
  })
})
