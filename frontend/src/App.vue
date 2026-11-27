<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { api, ApiError } from './api.js'

const todayUtc = () => new Date().toISOString().slice(0, 10)
const timeOf = (iso) => iso.slice(11, 16)

const date = ref(todayUtc())
const rooms = ref([])
const bookings = ref([])
const form = reactive({ roomId: null, bookerName: '', start: '09:00', end: '10:00' })
const fieldErrors = ref({})
const message = ref(null)
const submitting = ref(false)

const bookingsByRoom = computed(() =>
  Object.fromEntries(rooms.value.map((r) => [r.id, bookings.value.filter((b) => b.roomId === r.id)])),
)

async function loadBookings() {
  try {
    bookings.value = await api.bookings(date.value)
  } catch (e) {
    message.value = { type: 'error', text: e.message }
  }
}

function shiftDay(days) {
  const d = new Date(`${date.value}T00:00:00Z`)
  d.setUTCDate(d.getUTCDate() + days)
  date.value = d.toISOString().slice(0, 10)
  loadBookings()
}

async function submit() {
  fieldErrors.value = {}
  message.value = null
  submitting.value = true
  try {
    const booking = await api.createBooking({
      roomId: form.roomId,
      bookerName: form.bookerName,
      startUtc: form.start ? `${date.value}T${form.start}:00Z` : '',
      endUtc: form.end ? `${date.value}T${form.end}:00Z` : '',
    })
    const room = rooms.value.find((r) => r.id === booking.roomId)
    message.value = {
      type: 'success',
      text: `Booked ${room?.name} from ${timeOf(booking.startUtc)} to ${timeOf(booking.endUtc)} UTC.`,
    }
    form.bookerName = ''
    await loadBookings()
  } catch (e) {
    if (e instanceof ApiError && e.status === 400 && e.problem?.errors) {
      fieldErrors.value = e.problem.errors
      message.value = { type: 'error', text: 'Please fix the highlighted fields.' }
    } else {
      message.value = { type: 'error', text: e.message }
      if (e instanceof ApiError && e.status === 409) await loadBookings()
    }
  } finally {
    submitting.value = false
  }
}

async function cancel(booking) {
  message.value = null
  try {
    await api.cancelBooking(booking.id)
    message.value = { type: 'success', text: `Cancelled ${booking.bookerName}'s booking.` }
  } catch (e) {
    message.value = { type: 'error', text: e.message }
  }
  await loadBookings()
}

onMounted(async () => {
  try {
    rooms.value = await api.rooms()
    form.roomId = rooms.value[0]?.id ?? null
  } catch (e) {
    message.value = { type: 'error', text: e.message }
  }
  await loadBookings()
})
</script>

<template>
  <main>
    <header>
      <h1>Meeting rooms</h1>
      <p class="utc-note">All dates and times are in <strong>UTC</strong>.</p>
    </header>

    <section class="day-picker">
      <button type="button" @click="shiftDay(-1)" aria-label="Previous day">&larr;</button>
      <label>
        Day (UTC)
        <input type="date" v-model="date" @change="loadBookings" data-test="date" />
      </label>
      <button type="button" @click="shiftDay(1)" aria-label="Next day">&rarr;</button>
    </section>

    <p v-if="message" :class="['message', message.type]" role="status" data-test="message">
      {{ message.text }}
    </p>

    <form class="booking-form" @submit.prevent="submit" novalidate>
      <h2>New booking on {{ date }}</h2>
      <label>
        Room
        <select v-model="form.roomId" data-test="room">
          <option v-for="room in rooms" :key="room.id" :value="room.id">{{ room.name }}</option>
        </select>
        <span v-if="fieldErrors.roomId" class="field-error">{{ fieldErrors.roomId[0] }}</span>
      </label>
      <label>
        Your name
        <input v-model="form.bookerName" maxlength="100" data-test="name" />
        <span v-if="fieldErrors.bookerName" class="field-error">{{ fieldErrors.bookerName[0] }}</span>
      </label>
      <label>
        Start (UTC)
        <input type="time" v-model="form.start" data-test="start" />
        <span v-if="fieldErrors.startUtc" class="field-error">{{ fieldErrors.startUtc[0] }}</span>
      </label>
      <label>
        End (UTC)
        <input type="time" v-model="form.end" data-test="end" />
        <span v-if="fieldErrors.endUtc" class="field-error">{{ fieldErrors.endUtc[0] }}</span>
      </label>
      <button type="submit" :disabled="submitting" data-test="submit">Book</button>
    </form>

    <section class="rooms">
      <article v-for="room in rooms" :key="room.id" class="room" :data-test="`room-${room.id}`">
        <h2>{{ room.name }} <small>({{ room.capacity }} people)</small></h2>
        <ul v-if="bookingsByRoom[room.id]?.length">
          <li v-for="b in bookingsByRoom[room.id]" :key="b.id">
            <span>{{ timeOf(b.startUtc) }} to {{ timeOf(b.endUtc) }} UTC</span>
            <span class="who">{{ b.bookerName }}</span>
            <button type="button" @click="cancel(b)">Cancel</button>
          </li>
        </ul>
        <p v-else class="empty">No bookings.</p>
      </article>
    </section>
  </main>
</template>
