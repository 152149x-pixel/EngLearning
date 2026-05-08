<script setup lang="ts">
import { ref, computed } from 'vue';
import { ChevronLeft, ChevronRight } from 'lucide-vue-next';

const props = defineProps<{
  wordCounts: Record<string, number>; // Format: 'YYYY-MM-DD': count
  selectedDate: string | null;
}>();

const emit = defineEmits<{
  (e: 'select-date', date: string): void;
}>();

const today = new Date();
const currentMonth = ref(new Date(today.getFullYear(), today.getMonth(), 1));

const monthName = computed(() => {
  return currentMonth.value.toLocaleString('default', { month: 'long', year: 'numeric' });
});

const daysInMonth = computed(() => {
  const year = currentMonth.value.getFullYear();
  const month = currentMonth.value.getMonth();
  const date = new Date(year, month, 1);
  const days = [];

  // Fill leading empty days
  const firstDayOfWeek = date.getDay();
  for (let i = 0; i < firstDayOfWeek; i++) {
    days.push(null);
  }

  while (date.getMonth() === month) {
    days.push(new Date(date));
    date.setDate(date.getDate() + 1);
  }

  return days;
});

const prevMonth = () => {
  currentMonth.value = new Date(currentMonth.value.getFullYear(), currentMonth.value.getMonth() - 1, 1);
};

const nextMonth = () => {
  currentMonth.value = new Date(currentMonth.value.getFullYear(), currentMonth.value.getMonth() + 1, 1);
};

const formatDate = (date: Date) => {
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
};

const selectDate = (date: Date) => {
  emit('select-date', formatDate(date));
};

const isToday = (date: Date) => {
  return formatDate(date) === formatDate(today);
};

const isSelected = (date: Date) => {
  return props.selectedDate === formatDate(date);
};
</script>

<template>
  <div class="calendar-widget card">
    <div class="calendar-header">
      <button @click="prevMonth" class="nav-btn"><ChevronLeft :size="18" /></button>
      <span class="month-title">{{ monthName }}</span>
      <button @click="nextMonth" class="nav-btn"><ChevronRight :size="18" /></button>
    </div>

    <div class="calendar-grid">
      <div v-for="day in ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat']" :key="day" class="weekday-label">
        {{ day }}
      </div>

      <div v-for="(date, idx) in daysInMonth" :key="idx" class="calendar-day-cell">
        <template v-if="date">
          <div
            class="day-btn"
            :class="{
              'is-today': isToday(date),
              'is-selected': isSelected(date),
              'has-words': wordCounts[formatDate(date)] > 0
            }"
            @click="selectDate(date)"
          >
            <span class="day-num">{{ date.getDate() }}</span>
            <span v-if="wordCounts[formatDate(date)] > 0" class="word-badge">
              {{ wordCounts[formatDate(date)] }}
            </span>
          </div>
        </template>
      </div>
    </div>
  </div>
</template>

<style scoped>
.calendar-widget {
  padding: 16px;
  background: var(--bg-card);
  user-select: none;
  max-width: 380px;
  margin: 0 auto;
}

.calendar-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 12px;
}

.month-title {
  font-weight: 700;
  font-size: 1.1rem;
  color: var(--text-main);
}

.nav-btn {
  width: 32px;
  height: 32px;
  border-radius: 50%;
  background: var(--bg-app);
  color: var(--text-muted);
  display: grid;
  place-items: center;
}

.nav-btn:hover {
  background: var(--primary-light);
  color: var(--primary);
}

.calendar-grid {
  display: grid;
  grid-template-columns: repeat(7, 1fr);
  gap: 4px;
}

.weekday-label {
  text-align: center;
  font-size: 0.7rem;
  font-weight: 700;
  color: var(--text-light);
  text-transform: uppercase;
  padding-bottom: 8px;
}

.calendar-day-cell {
  aspect-ratio: 1;
  display: flex;
  align-items: center;
  justify-content: center;
}

.day-btn {
  width: 40px;
  height: 40px;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  border-radius: 8px;
  cursor: pointer;
  position: relative;
  transition: all 0.2s;
  border: 1px solid transparent;
}

.day-btn:hover {
  background: var(--bg-app);
}

.day-num {
  font-weight: 600;
  font-size: 1rem;
}

.word-badge {
  position: absolute;
  top: 0px;
  right: 0px;
  background: var(--primary);
  color: white;
  font-size: 0.6rem;
  padding: 1px 4px;
  border-radius: 4px;
  font-weight: 800;
  z-index: 1;
}

.day-btn.has-words {
  background: var(--primary-light);
  color: var(--primary);
}

.day-btn.is-today {
  border-color: var(--primary);
}

.day-btn.is-selected {
  background: var(--primary);
  color: white;
}

.day-btn.is-selected .word-badge {
  background: white;
  color: var(--primary);
}

@media (max-width: 768px) {
  .calendar-widget { max-width: 320px; }
  .day-btn { width: 32px; height: 32px; }
  .day-num { font-size: 0.85rem; }
}
</style>
